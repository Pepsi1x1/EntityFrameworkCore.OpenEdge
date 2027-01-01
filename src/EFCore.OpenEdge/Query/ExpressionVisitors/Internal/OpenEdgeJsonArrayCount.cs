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
    internal static SqlExpression? Translate(ScalarSubqueryExpression aggregate,
        ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        if (aggregate.Subquery is not
            {
                Tables: [FromSqlExpression positions], Predicate: { } predicate, IsDistinct: false,
                Limit: null, Offset: null, Having: null, GroupBy.Count: 0, Orderings.Count: 0,
                Projection: [{ Expression: SqlFunctionExpression
                    { Name: "COUNT", IsBuiltIn: true, Arguments: [SqlFragmentExpression { Sql: "*" }] } }]
            }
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
            if (path is not SqlConstantExpression { Value: string array }
                || Comparison(filter, document, array, ordinal, sql, text) is not { } request)
            {
                return null;
            }

            SqlExpression token = OpenEdgeJsonScalar.Lookup(document, request, sql, text);
            result = sql.Convert(token, typeof(int), mappings.GetMapping(typeof(int)));
        }

        // A SQL-null document has zero elements, including when its optional
        // owner is absent and OpenEdge propagates NULL before invoking Java.
        SqlExpression count = sql.Coalesce(result, sql.Constant(0, result.TypeMapping));
        return aggregate.Type == count.Type ? count : sql.Convert(count, aggregate.Type, aggregate.TypeMapping);
    }

    private static SqlExpression? Comparison(SqlExpression filter, ColumnExpression document,
        string array, ColumnExpression ordinal, ISqlExpressionFactory sql, RelationalTypeMapping text)
    {
        if (filter is not SqlBinaryExpression comparison)
        {
            return null;
        }

        bool reverse = comparison.Right is JsonScalarExpression;
        SqlExpression field = reverse ? comparison.Right : comparison.Left;
        SqlExpression bound = reverse ? comparison.Left : comparison.Right;
        if (field is not JsonScalarExpression { Json: ColumnExpression owner } scalar
            || owner.TableAlias != document.TableAlias || owner.Name != document.Name
            || bound is not (SqlParameterExpression or SqlConstantExpression { Value: not null })
            || scalar.TypeMapping?.Converter != null || bound.TypeMapping?.Converter != null
            || scalar.Type != bound.Type || scalar.Type != typeof(int) && scalar.Type != typeof(long))
        {
            return null;
        }

        string? operation = comparison.OperatorType switch
        {
            ExpressionType.Equal => "EQ",
            ExpressionType.NotEqual => "NE",
            ExpressionType.GreaterThan => reverse ? "LT" : "GT",
            ExpressionType.GreaterThanOrEqual => reverse ? "LE" : "GE",
            ExpressionType.LessThan => reverse ? "GT" : "LT",
            ExpressionType.LessThanOrEqual => reverse ? "GE" : "LE",
            _ => null
        };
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
        return sql.Add(request, sql.Constant(pointer.ToString(), text), text);
    }
}
