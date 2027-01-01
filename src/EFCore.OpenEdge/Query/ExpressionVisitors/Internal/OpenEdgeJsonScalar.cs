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

/// <summary>Translates JSON paths on bounded columns through the optional SQL lookup function.</summary>
internal static class OpenEdgeJsonScalar
{
    internal static bool IsBounded(ColumnExpression column)
        => column.TypeMapping is OpenEdgeJsonTypeMapping document
            && string.Equals(document.StoreTypeNameBase, "varchar", StringComparison.OrdinalIgnoreCase)
            && document.Size is > 0 and <= OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH;

    internal static SqlExpression ArrayLength(ColumnExpression document, IReadOnlyList<PathSegment> segments,
        ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        RelationalTypeMapping text = mappings.GetMapping(typeof(string));
        SqlExpression path = Pointer(segments, sql, text, length: true);
        SqlExpression count = Lookup(document, path, sql, text);
        return sql.Convert(count, typeof(int), mappings.GetMapping(typeof(int)));
    }

    internal static SqlExpression Translate(JsonScalarExpression scalar, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        // OpenEdge rejects CLOB arguments to scalar functions. Even an explicit
        // conversion of a nonempty CLOB to VARCHAR can silently return empty text.
        if (scalar.Path.Count == 0 || scalar.Json is not ColumnExpression column
            || !IsBounded(column) && !OpenEdgePrimitiveCollection.IsBoundedArray(column))
        {
            return scalar;
        }

        RelationalTypeMapping text = mappings.GetMapping(typeof(string));
        return Read(scalar, column, sql, text);
    }

    internal static SqlExpression Read(JsonScalarExpression scalar, ColumnExpression column,
        ISqlExpressionFactory sql, RelationalTypeMapping text)
    {
        SqlExpression path = Pointer(scalar.Path, sql, text);
        RelationalTypeMapping? mapping = scalar.TypeMapping;
        Type providerType = mapping?.Converter?.ProviderClrType ?? scalar.Type;
        bool asText = providerType == typeof(string) || mapping is OpenEdgeJsonTypeMapping;
        SqlExpression token = Lookup(column, path, sql, text);
        SqlExpression present = sql.Function("NULLIF", [token, sql.Constant("0", text)],
            nullable: true, argumentsPropagateNullability: [false, false], typeof(string), text);
        SqlExpression value = sql.Function("SUBSTRING", [present, sql.Constant(2)],
            nullable: true, argumentsPropagateNullability: [true, false], asText ? scalar.Type : typeof(string), asText ? mapping : text);

        if (asText)
        {
            return value;
        }

        if (providerType == typeof(DateTime))
        {
            value = sql.Function("REPLACE", [value, sql.Constant("T", text), sql.Constant(" ", text)],
                nullable: true, argumentsPropagateNullability: [true, false, false], typeof(string), text);
            if (column.TypeMapping?.ElementTypeMapping != null)
            {
                // DateTime's JSON writer appends Z for UTC. OpenEdge TIMESTAMP
                // holds the calendar fields without a timezone suffix.
                value = sql.Function("REPLACE", [value, sql.Constant("Z", text), sql.Constant(string.Empty, text)],
                    nullable: true, argumentsPropagateNullability: [true, false, false], typeof(string), text);
            }
        }

        return sql.Convert(value, scalar.Type, mapping);
    }

    internal static (SqlFunctionExpression Token, ColumnExpression Document, SqlConstantExpression Path)? MatchLookup(
        SqlExpression expression)
    {
        if (expression is SqlUnaryExpression { OperatorType: ExpressionType.Convert } conversion)
        {
            expression = conversion.Operand;
        }

        if (expression is SqlFunctionExpression
            {
                IsBuiltIn: true, Instance: null, Name: "SUBSTRING",
                Arguments: [SqlFunctionExpression present, SqlConstantExpression { Value: 2 }]
            }
            && present is
            {
                IsBuiltIn: true, Instance: null, Name: "NULLIF",
                Arguments: [SqlFunctionExpression token, SqlConstantExpression { Value: "0" }]
            }
            && token is
            {
                Instance: null, Name: OpenEdgeJsonFunctions.FUNCTION_NAME,
                Arguments: [ColumnExpression { TypeMapping: OpenEdgeJsonTypeMapping } document, SqlConstantExpression { Value: string } path]
            })
        {
            return (token, document, path);
        }

        return null;
    }

    internal static SqlExpression RebindLookup(SqlExpression projected,
        (SqlFunctionExpression Token, ColumnExpression Document, SqlConstantExpression Path) lookup,
        ColumnExpression document, string? schema, ISqlExpressionFactory sql)
    {
        // A column on EF's derived table may have lost the owning schema. Restore
        // it from the physical document while retaining the original cast and path.
        SqlFunctionExpression token = lookup.Token;
        string? owner = token.Schema ?? schema;
        SqlExpression direct = owner == null
            ? token.Update(null, [document, lookup.Path])
            : sql.Function(owner, token.Name, [document, lookup.Path], token.IsNullable, [false, false],
                token.Type, token.TypeMapping);
        return (SqlExpression)ReplacingExpressionVisitor.Replace(token, direct, projected);
    }

    internal static void AppendProperty(StringBuilder pointer, string property)
        => pointer.Append(property.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal));

    internal static SqlExpression Lookup(ColumnExpression column, SqlExpression path, ISqlExpressionFactory sql,
        RelationalTypeMapping text)
    {
        string? owner = column.Column?.Table.Schema;
        return owner == null
            ? sql.Function(OpenEdgeJsonFunctions.FUNCTION_NAME, [column, path], true, [false, false], typeof(string), text)
            : sql.Function(owner, OpenEdgeJsonFunctions.FUNCTION_NAME, [column, path], true, [false, false], typeof(string), text);
    }

    private static SqlExpression Pointer(IReadOnlyList<PathSegment> segments, ISqlExpressionFactory sql,
        RelationalTypeMapping text, bool length = false)
    {
        StringBuilder literal = new StringBuilder(length ? "#" : string.Empty);
        SqlExpression? path = null;
        foreach (PathSegment segment in segments)
        {
            literal.Append('/');
            if (segment.PropertyName is string property)
            {
                AppendProperty(literal, property);
            }
            else if (segment.ArrayIndex is SqlConstantExpression { Value: int index })
            {
                literal.Append(index.ToString(CultureInfo.InvariantCulture));
            }
            else if (segment.ArrayIndex is SqlExpression position)
            {
                SqlExpression prefix = sql.Constant(literal.ToString(), text);
                path = path == null ? prefix : sql.Add(path, prefix, text);
                path = sql.Add(path, sql.Convert(position, typeof(string), text), text);
                literal.Clear();
            }
            else
            {
                throw new NotSupportedException("The JSON path must contain property names or array positions.");
            }
        }

        SqlExpression suffix = sql.Constant(literal.ToString(), text);
        return path == null ? suffix : literal.Length == 0 ? path : sql.Add(path, suffix, text);
    }
}
