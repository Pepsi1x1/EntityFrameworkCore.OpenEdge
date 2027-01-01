#nullable enable

using System;
using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Counts JSON elements in a single scan, without correlating an ordinal relation through TPC unions.</summary>
internal static class OpenEdgeJsonArrayCount
{
    internal static SqlExpression? Translate(ExistsExpression exists,
        ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        // Comparing the correlated element directly with an ODBC marker can
        // leave its type unresolved. The parser can count matches in one pass.
        if (exists.Subquery is not
            {
                IsDistinct: false, Projection.Count: 0, Limit: null, Offset: null,
                Having: null, GroupBy.Count: 0, Orderings.Count: 0
            } query || CountMatches(query, sql, mappings) is not { } count)
        {
            return null;
        }

        return sql.GreaterThan(count, sql.Constant(0, count.TypeMapping));
    }

    internal static SqlExpression? Translate(ScalarSubqueryExpression aggregate,
        ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        if (OpenEdgeJsonNestedAggregate.Translate(aggregate, sql, mappings) is { } nested)
        {
            return nested;
        }

        if (aggregate.Subquery is not
            {
                IsDistinct: false,
                Limit: null, Offset: null, Having: null, GroupBy.Count: 0, Orderings.Count: 0,
                Projection: [{ Expression: SqlFunctionExpression
                    { Name: "COUNT", IsBuiltIn: true, Arguments: [SqlFragmentExpression { Sql: "*" }] } }]
            })
        {
            return null;
        }

        if (aggregate.Subquery is { Tables: [SelectExpression page], Predicate: null })
        {
            return page.IsDistinct
                ? OpenEdgeJsonNestedAggregate.CountDistinct(aggregate, page, sql, mappings)
                : CountPage(aggregate, page, sql);
        }

        SqlExpression? count = CountMatches(aggregate.Subquery, sql, mappings);
        return count == null || aggregate.Type == count.Type ? count : sql.Convert(count, aggregate.Type, aggregate.TypeMapping);
    }

    private static SqlExpression? CountMatches(SelectExpression query,
        ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        if (query is not { Tables: [FromSqlExpression positions], Predicate: { } predicate }
            || positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is not string name)
        {
            return null;
        }

        SqlExpression? filter = null;
        if (predicate is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } conjunction)
        {
            predicate = conjunction.Left;
            filter = conjunction.Right;
        }

        if (predicate is not SqlBinaryExpression
            {
                OperatorType: ExpressionType.LessThan, Left: ColumnExpression ordinal,
                Right: SqlUnaryExpression { OperatorType: ExpressionType.Convert, Operand: SqlFunctionExpression
                    { Name: OpenEdgeJsonFunctions.FUNCTION_NAME, Arguments: [ColumnExpression document, SqlExpression path] } } length
            }
            || ordinal.Name != name || ordinal.TableAlias != positions.Alias)
        {
            return null;
        }

        SqlExpression result = length;
        if (filter != null)
        {
            RelationalTypeMapping text = mappings.GetMapping(typeof(string));
            if (path is not SqlConstantExpression { Value: string array })
            {
                return null;
            }

            if (OpenEdgeJsonDistinct.Count(filter, document, array, ordinal, sql, text) is { } distinct)
            {
                result = distinct;
            }
            else if (Comparison(filter, document, array, ordinal, sql, text) is { } request)
            {
                SqlExpression token = OpenEdgeJsonScalar.Lookup(document, request.Pointer, sql, text);
                SqlExpression matches = sql.Convert(token, typeof(int), mappings.GetMapping(typeof(int)));
                result = request.Complement ? sql.Subtract(length, matches) : matches;
            }
            else
            {
                return null;
            }
        }

        // A SQL-null document has zero elements, including when its optional
        // owner is absent and OpenEdge propagates NULL before invoking Java.
        return sql.Coalesce(result, sql.Constant(0, result.TypeMapping));
    }

    private static SqlExpression? CountPage(ScalarSubqueryExpression aggregate,
        SelectExpression page, ISqlExpressionFactory sql)
    {
        if (page is not { Tables: [FromSqlExpression positions], IsDistinct: false, GroupBy.Count: 0, Having: null }
            || positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION) == null
            || page is { Offset: null, Limit: null } || aggregate.Type != typeof(int)
            || page.Offset is not (null or SqlConstantExpression { Value: int } or SqlParameterExpression)
            || page.Limit is not (null or SqlConstantExpression { Value: int } or SqlParameterExpression))
        {
            return null;
        }

        // A page changes cardinality independently of the order of the rows.
        // OpenEdge cannot see the outer document inside a derived OFFSET/FETCH,
        // so count the filtered rows first, then apply Skip and Take to the count.
        SelectExpression allRows = aggregate.Subquery.Update(
            page.Tables, page.Predicate, [], null, aggregate.Subquery.Projection, [], null, null);
        SqlExpression count = aggregate.Update(allRows);
        SqlExpression zero = sql.Constant(0, aggregate.TypeMapping);
        if (page.Offset != null)
        {
            SqlExpression skipped = Nonnegative(page.Offset);
            SqlExpression remaining = sql.Subtract(count, skipped);
            count = Nonnegative(remaining);
        }

        if (page.Limit != null)
        {
            SqlExpression limit = Nonnegative(page.Limit);
            count = sql.Function("LEAST", [count, limit], false, [false, false], typeof(int), aggregate.TypeMapping);
        }

        return count;

        SqlExpression Nonnegative(SqlExpression value)
            => value is SqlConstantExpression { Value: int number } literal
                ? sql.Constant(Math.Max(0, number), literal.IsSensitive, aggregate.TypeMapping)
                : sql.Function("GREATEST", [zero, value], false, [false, false], typeof(int), aggregate.TypeMapping);
    }

    internal static string? Operator(ExpressionType type, bool reverse)
        => type switch
        {
            ExpressionType.Equal => "EQ",
            ExpressionType.NotEqual => "NE",
            ExpressionType.GreaterThan => reverse ? "LT" : "GT",
            ExpressionType.GreaterThanOrEqual => reverse ? "LE" : "GE",
            ExpressionType.LessThan => reverse ? "GT" : "LT",
            ExpressionType.LessThanOrEqual => reverse ? "GE" : "LE",
            _ => null
        };

    private static (SqlExpression Pointer, bool Complement)? Comparison(SqlExpression filter, ColumnExpression document,
        string array, ColumnExpression ordinal, ISqlExpressionFactory sql, RelationalTypeMapping text)
    {
        if (filter is not SqlBinaryExpression comparison)
        {
            return null;
        }

        // EF compensates nullable inequality with "field <> value OR field IS NULL".
        // The parser's NE comparison excludes nulls. Subtracting equal elements
        // from the array length also counts null or missing properties.
        bool complement = comparison.OperatorType == ExpressionType.OrElse;
        if (complement)
        {
            SqlBinaryExpression? unequal = CompensatedInequality(comparison.Left, comparison.Right)
                ?? CompensatedInequality(comparison.Right, comparison.Left);
            if (unequal == null)
            {
                return null;
            }

            comparison = unequal;
        }

        bool reverse = comparison.Right is JsonScalarExpression;
        SqlExpression field = reverse ? comparison.Right : comparison.Left;
        // EF has already replaced parameters whose value is null with a SQL
        // null constant. A remaining parameter can still have a nullable CLR type.
        SqlExpression bound = reverse ? comparison.Left : comparison.Right;
        if (field is not JsonScalarExpression { Json: ColumnExpression owner } scalar
            || owner.TableAlias != document.TableAlias || owner.Name != document.Name
            || bound is not (SqlParameterExpression or SqlConstantExpression { Value: not null })
            || scalar.TypeMapping?.Converter != null || bound.TypeMapping?.Converter != null
            || scalar.Type != bound.Type || scalar.Type != typeof(int) && scalar.Type != typeof(long))
        {
            return null;
        }

        string? operation = complement ? "EQ" : Operator(comparison.OperatorType, reverse);
        if (operation == null)
        {
            return null;
        }

        int depth = -1;
        StringBuilder pointer = new StringBuilder();
        for (int index = 0; index < scalar.Path.Count; index++)
        {
            PathSegment segment = scalar.Path[index];
            if (segment.PropertyName != null)
            {
                pointer.Append('/');
                OpenEdgeJsonScalar.AppendProperty(pointer, segment.PropertyName);
            }
            else if (depth < 0 && ordinal.Equals(segment.ArrayIndex) && array == "#" + pointer)
            {
                depth = index;
            }
            else
            {
                return null;
            }
        }

        if (depth < 0 || depth == scalar.Path.Count - 1)
        {
            return null;
        }

        // All property names come from the model. Keep parameter values bound
        // so cached SQL can be reused safely for a different comparison value.
        string prefix = "!" + operation + ":" + depth.ToString(CultureInfo.InvariantCulture) + ":";
        SqlExpression start = sql.Constant(prefix, text);
        SqlExpression threshold = sql.Convert(bound, typeof(string), text);
        SqlExpression request = sql.Add(start, threshold, text);
        return (sql.Add(request, sql.Constant(pointer.ToString(), text), text), complement);
    }

    private static SqlBinaryExpression? CompensatedInequality(SqlExpression predicate, SqlExpression nullTest)
        => predicate is SqlBinaryExpression { OperatorType: ExpressionType.NotEqual } unequal
            && nullTest is SqlUnaryExpression { OperatorType: ExpressionType.Equal, Operand: JsonScalarExpression field }
            && (field.Equals(unequal.Left) || field.Equals(unequal.Right))
                ? unequal : null;
}
