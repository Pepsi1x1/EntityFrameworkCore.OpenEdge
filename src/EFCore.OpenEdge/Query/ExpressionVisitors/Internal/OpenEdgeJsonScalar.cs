#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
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
    internal static SqlExpression Translate(JsonScalarExpression scalar, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        // OpenEdge rejects CLOB arguments to scalar functions. Even an explicit
        // conversion of a nonempty CLOB to VARCHAR can silently return empty text.
        if (scalar.Path.Count == 0 || scalar.Json is not ColumnExpression { TypeMapping: OpenEdgeJsonTypeMapping document } column
            || !string.Equals(document.StoreTypeNameBase, "varchar", StringComparison.OrdinalIgnoreCase))
        {
            return scalar;
        }

        string? owner = column.Column?.Table.Schema;
        RelationalTypeMapping text = mappings.GetMapping(typeof(string));
        SqlExpression path = Pointer(scalar.Path, sql, text);
        RelationalTypeMapping? mapping = scalar.TypeMapping;
        Type providerType = mapping?.Converter?.ProviderClrType ?? scalar.Type;
        bool asText = providerType == typeof(string) || mapping is OpenEdgeJsonTypeMapping;
        SqlExpression token = owner == null
            ? sql.Function(OpenEdgeJsonFunctions.FUNCTION_NAME, [column, path], true, [false, false], typeof(string), text)
            : sql.Function(owner, OpenEdgeJsonFunctions.FUNCTION_NAME, [column, path], true, [false, false], typeof(string), text);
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
        }

        return sql.Convert(value, scalar.Type, mapping);
    }

    private static SqlExpression Pointer(IReadOnlyList<PathSegment> segments, ISqlExpressionFactory sql, RelationalTypeMapping text)
    {
        StringBuilder literal = new StringBuilder();
        SqlExpression? path = null;
        foreach (PathSegment segment in segments)
        {
            literal.Append('/');
            if (segment.PropertyName is string property)
            {
                literal.Append(property.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal));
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
