#nullable enable

using System;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using EntityFrameworkCore.OpenEdge.Storage;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Reduces nested JSON arrays without nesting SQL aggregates or correlated derived tables.</summary>
internal static class OpenEdgeJsonNestedAggregate
{
    internal static SqlExpression? Translate(ScalarSubqueryExpression scalar,
        ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        SelectExpression outer = scalar.Subquery;
        if (outer.Projection is not [{ Expression: SqlFunctionExpression
            {
                IsBuiltIn: true, Name: "COALESCE", Arguments: [SqlFunctionExpression
                {
                    IsBuiltIn: true, Name: "SUM", Arguments: [ScalarSubqueryExpression child]
                } sumFunction, SqlConstantExpression { Value: 0 or 0L }]
            } }]
            || child.Subquery.Projection is not [{ Expression: SqlFunctionExpression
            {
                IsBuiltIn: true, Name: "MIN" or "MAX", Arguments: [JsonScalarExpression { TypeMapping.Converter: null } value]
            } aggregate }]
            || sumFunction.Type != value.Type || scalar.TypeMapping?.ClrType != value.Type
            || value.Type != typeof(int) && value.Type != typeof(long))
        {
            return null;
        }

        // EF can infer Int32 from the COALESCE fallback even for a BIGINT
        // sum. Use the aggregate's type and the original result mapping.
        string operation = aggregate.Name == "MAX" ? "$MX" : "$MN";
        return Reduce(outer, child.Subquery, value, operation, scalar.TypeMapping, sql, mappings);
    }

    internal static SqlExpression? CountDistinct(ScalarSubqueryExpression count, SelectExpression source,
        ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        // Restrict structural equality to JSON subtrees. A projected scalar
        // such as a string must still use its database comparison rules.
        if (source.Projection is not [{ Expression: JsonScalarExpression { TypeMapping: OpenEdgeJsonTypeMapping } value }]
            || count.TypeMapping?.ClrType != count.Type
            || count.Type != typeof(int) && count.Type != typeof(long))
        {
            return null;
        }

        return Reduce(source, null, value, "^C", count.TypeMapping, sql, mappings);
    }

    private static SqlExpression? Reduce(SelectExpression source, SelectExpression? nested, JsonScalarExpression value,
        string operation, RelationalTypeMapping resultMapping, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        if (value.Json is not ColumnExpression document || !OpenEdgeJsonScalar.IsBounded(document))
        {
            return null;
        }

        // Each wildcard must be the unrestricted ordinal of the same JSON
        // path. A filter, another document or a page changes the reduction.
        int first = -1;
        int second = -1;
        StringBuilder path = new StringBuilder();
        for (int i = 0; i < value.Path.Count; i++)
        {
            PathSegment segment = value.Path[i];
            if (segment.PropertyName is string name)
            {
                path.Append('/');
                OpenEdgeJsonScalar.AppendProperty(path, name);
                continue;
            }

            SelectExpression? array = first < 0 ? source : nested;
            if (second >= 0 || array == null || array.IsDistinct != (nested == null)
                || segment.ArrayIndex is not ColumnExpression index
                || !IsArray(array, value, i, index, document, sql, mappings))
            {
                return null;
            }

            if (first < 0)
            {
                first = i;
            }
            else
            {
                second = i;
            }
        }

        if (first < 0 || first >= value.Path.Count - 1 || value.Path.Count > 128
            || nested != null && (second <= first + 1 || second >= value.Path.Count - 1))
        {
            return null;
        }

        string pointer = nested == null
            ? string.Create(CultureInfo.InvariantCulture, $"{operation}:{first}{path}")
            : string.Create(CultureInfo.InvariantCulture, $"{operation}:{first}:{second}{path}");
        if (pointer.Contains('\0') || Encoding.UTF8.GetByteCount(pointer) > OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH + 1)
        {
            return null;
        }

        RelationalTypeMapping text = mappings.GetMapping(typeof(string));
        SqlExpression token = OpenEdgeJsonScalar.Lookup(document, sql.Constant(pointer, text), sql, text);
        SqlExpression present = sql.Function("NULLIF", [token, sql.Constant("0", text)], true, [false, false], typeof(string), text);
        SqlExpression number = sql.Function("SUBSTRING", [present, sql.Constant(2)], true, [true, false], typeof(string), text);
        // A previous function version returns the missing marker for unknown
        // requests. Fail conversion instead of silently treating it as zero.
        string error = nested == null ? "UPGRADE_EF_JSON_TOKEN_FOR_DISTINCT_COUNT" : "UPGRADE_EF_JSON_TOKEN_FOR_NESTED_SUM";
        SqlExpression fallback = sql.Constant(error, text);
        if (document.IsNullable)
        {
            fallback = sql.Case([new CaseWhenClause(sql.IsNull(document), sql.Constant("0", text))], fallback);
        }

        return sql.Convert(sql.Coalesce(number, fallback), resultMapping.ClrType, resultMapping);
    }

    private static bool IsArray(SelectExpression query, JsonScalarExpression scalar, int depth,
        ColumnExpression index, ColumnExpression document, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        if (query is not
            {
                GroupBy.Count: 0, Having: null, Orderings.Count: 0,
                Limit: null, Offset: null, Tables: [FromSqlExpression positions],
                Predicate: SqlBinaryExpression { OperatorType: ExpressionType.LessThan } range
            }
            || positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is not string name
            || index.TableAlias != positions.Alias || index.Name != name || !index.Equals(range.Left))
        {
            return false;
        }

        SqlExpression length = OpenEdgeJsonScalar.ArrayLength(document, scalar.Path.Take(depth).ToArray(), sql, mappings);
        return length.Equals(range.Right);
    }
}
