#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using EntityFrameworkCore.OpenEdge.Storage;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Builds typed partial setters on bounded structural JSON documents.</summary>
internal static class OpenEdgeJsonUpdate
{
    internal const int MAX_DEPTH = 128;

    internal static SqlExpression? Create(Expression target, SqlExpression value, SqlExpression? previous,
        RelationalQueryableMethodTranslatingExpressionVisitorDependencies dependencies)
    {
        (ColumnExpression? column, IReadOnlyList<PathSegment> path, string? kind) = target switch
        {
            JsonScalarExpression { Json: ColumnExpression document } scalar => (document, scalar.Path, Kind(scalar)),
            JsonQueryExpression query => (query.JsonColumn, query.Path, "J"),
            _ => (null, Array.Empty<PathSegment>(), null)
        };
        if (column?.TypeMapping?.Size is not int width || !OpenEdgeJsonScalar.IsBounded(column) || kind == null
            || path.Count is 0 or > MAX_DEPTH || Pointer(path) is not { } pointer
            || value is not (SqlParameterExpression or SqlConstantExpression) && OpenEdgeLargeObject.IsLargeObject(value.TypeMapping)
            || value is SqlConstantExpression { Value: string literal }
                && Encoding.UTF8.GetByteCount(literal) > OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE
            || value is JsonScalarExpression { Json: ColumnExpression source } && !OpenEdgeJsonScalar.IsBounded(source))
        {
            return null;
        }

        ISqlExpressionFactory sql = dependencies.SqlExpressionFactory;
        RelationalTypeMapping text = dependencies.TypeMappingSource.GetMapping(typeof(string));
        List<SqlExpression> arguments = [column];
        if (previous != null)
        {
            // Never nest Java calls for multiple setters. Keep the paths and
            // their inputs flat until the parameter processor builds one patch.
            if (previous is not SqlFunctionExpression { Name: OpenEdgeJsonUpdateFunctions.FUNCTION_NAME, Arguments: { } inputs }
                || !column.Equals(inputs[0]) || (inputs.Count - 2) / 3 >= OpenEdgeJsonTemplate.MAX_SETTERS
                || value is not (SqlConstantExpression or SqlParameterExpression))
            {
                return null;
            }

            for (int i = 1; i < inputs.Count - 1; i += 3)
            {
                if (inputs[i] is not SqlConstantExpression { Value: string other }
                    || inputs[i + 2] is not (SqlConstantExpression or SqlParameterExpression)
                    || other == pointer || other.StartsWith(pointer + "/", StringComparison.Ordinal)
                    || pointer.StartsWith(other + "/", StringComparison.Ordinal))
                {
                    return null;
                }

                arguments.AddRange([inputs[i], inputs[i + 1], inputs[i + 2]]);
            }
        }

        arguments.AddRange([sql.Constant(pointer, text), sql.Constant(kind, text), value, sql.Constant(width)]);
        string? schema = column.Column?.Table.Schema;
        const string NAME = OpenEdgeJsonUpdateFunctions.FUNCTION_NAME;
        bool[] propagate = new bool[arguments.Count];
        return schema == null
            ? sql.Function(NAME, arguments, true, propagate, typeof(string), text)
            : sql.Function(schema, NAME, arguments, true, propagate, typeof(string), text);
    }

    private static string? Kind(JsonScalarExpression target)
    {
        if (target.TypeMapping is OpenEdgeJsonTypeMapping or { ElementTypeMapping: not null })
        {
            return "J";
        }

        Type type = target.TypeMapping?.Converter?.ProviderClrType ?? target.Type;
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(bool))
        {
            return "B";
        }

        if (type == typeof(string) || type == typeof(Guid))
        {
            return "S";
        }

        return type == typeof(short) || type == typeof(int) || type == typeof(long) || type == typeof(decimal)
            || type == typeof(byte) || type == typeof(sbyte) || type == typeof(ushort) || type == typeof(uint) ? "N" : null;
    }

    private static string? Pointer(IReadOnlyList<PathSegment> path)
    {
        // Distinguish numeric property names from array positions, including
        // when the target document contains an unexpected container type.
        StringBuilder pointer = new StringBuilder();
        foreach (PathSegment segment in path)
        {
            if (segment.PropertyName is { } property)
            {
                pointer.Append("/P");
                OpenEdgeJsonScalar.AppendProperty(pointer, property);
            }
            else if (segment.ArrayIndex is SqlConstantExpression { Value: int index and >= 0 })
            {
                pointer.Append("/I").Append(index.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                return null;
            }
        }

        string result = pointer.ToString();
        return Encoding.UTF8.GetByteCount(result) <= OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE ? result : null;
    }

    internal static SqlExpression Guard(SqlFunctionExpression function, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings,
        Func<SqlParameterExpression, object?> readParameter)
    {
        if (function.Arguments is not [ColumnExpression document, _, _, _, .., SqlConstantExpression { Value: int width } size]
            || !OpenEdgeJsonScalar.IsBounded(document) || document.TypeMapping?.Size != width)
        {
            return function;
        }

        // Add the barriers after nullability processing, when child JSON lookups
        // have become SQL values. A missing path can produce SQL NULL even for
        // a required member. The Java bridge must never receive a null reference.
        RelationalTypeMapping text = mappings.GetMapping(typeof(string));
        RelationalTypeMapping bounded = text.WithStoreTypeAndSize($"VARCHAR({width})", width);
        SqlExpression input = Coalesce(document, "null", bounded, text);
        SqlExpression result = function.Arguments.Count > 5 || function.Arguments[3] is SqlParameterExpression
            ? OpenEdgeJsonTemplate.Build(function, input, size, text, sql, readParameter)
            : ApplyValue(function, input, size, text, sql);
        if (!document.IsNullable)
        {
            return result;
        }

        SqlExpression absent = sql.Constant(null, typeof(string), bounded);
        return sql.Case([new CaseWhenClause(sql.IsNull(document), absent)], result);
    }

    private static SqlExpression ApplyValue(SqlFunctionExpression function, SqlExpression input, SqlConstantExpression size,
        RelationalTypeMapping text, ISqlExpressionFactory sql)
    {
        if (function.Arguments is not [_, SqlConstantExpression path, SqlConstantExpression { Value: string kind } code,
                SqlExpression value, _])
        {
            throw new InvalidOperationException("A JSON setter requires a typed property path and one replacement.");
        }

        RelationalTypeMapping argument = kind is "B" or "N" ? text.WithStoreTypeAndSize("VARCHAR(64)", 64) : text;
        SqlExpression mode;
        SqlExpression payload;
        if (value is SqlConstantExpression { Value: null })
        {
            mode = sql.Constant("Z", text);
            payload = sql.Constant(" ", text);
        }
        else if (value is SqlConstantExpression)
        {
            mode = code;
            payload = sql.Convert(value, typeof(string), argument);
        }
        else
        {
            SqlExpression serialized = sql.Convert(value, typeof(string), argument);
            CaseWhenClause missing = new CaseWhenClause(sql.IsNull(serialized), sql.Constant("Z", text));
            mode = sql.Case([missing], code);
            payload = Coalesce(serialized, " ", argument, text);
        }
        return function.Update(null, [input, path, mode, payload, size]);
    }

    private static SqlExpression Coalesce(SqlExpression input, string fallback, RelationalTypeMapping type, RelationalTypeMapping text)
    {
        // OpenEdge derives COALESCE width from the last argument.
        SqlConstantExpression literal = new SqlConstantExpression(fallback, typeof(string), text);
        SqlUnaryExpression typed = new SqlUnaryExpression(ExpressionType.Convert, literal, typeof(string), type);
        return new SqlFunctionExpression("COALESCE", [input, typed], false, [false, false], typeof(string), type);
    }
}
