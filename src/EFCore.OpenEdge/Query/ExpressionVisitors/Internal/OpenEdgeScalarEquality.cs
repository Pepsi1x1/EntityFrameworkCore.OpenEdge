#nullable enable

using System;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Projects an independent first row once for equality and the accompanying null comparison.</summary>
internal static class OpenEdgeScalarEquality
{
    private const string FIRST = "oe_first";
    private const string VALUE = "oe_value";

    internal static SelectExpression Rewrite(SelectExpression select, ISqlExpressionFactory sql)
    {
        if (select.Predicate is not SqlBinaryExpression { OperatorType: ExpressionType.OrElse } predicate
            || OpenEdgeCorrelatedApply.Equality(predicate, sql) is not { } comparison
            || select.Tables.Count == 0 || select.Tables.Any(UsesAlias))
        {
            return select;
        }

        (SqlExpression column, SqlExpression candidate) = comparison.Left is ColumnExpression
            ? (comparison.Left, comparison.Right) : (comparison.Right, comparison.Left);
        if (column is not ColumnExpression || candidate is not ScalarSubqueryExpression scalar
            || scalar.Subquery is not
            {
                Tables: [{ Alias: { } alias } source, InnerJoinExpression
                {
                    Table: TableExpression joined,
                    JoinPredicate: SqlBinaryExpression
                    {
                        OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
                    }
                }],
                Projection: [{ Expression: ColumnExpression value }], Predicate: null,
                GroupBy.Count: 0, Having: null, IsDistinct: false, Offset: null, Limit: SqlConstantExpression { Value: 1 },
                Orderings.Count: > 0
            } query || !OpenEdgeCorrelatedApply.IsIndependentSource(source)
            || left.TableAlias == right.TableAlias || !Local(left) || !Local(right) || !Local(value)
            || query.Orderings.Any(order => order.Expression is not ColumnExpression key || !Local(key)))
        {
            return select;
        }

        // OpenEdge fails to plan a repeated ordered FETCH across joined tables.
        // LEFT JOIN retains one null scalar when the independent source is empty.
        SelectExpression first = query.Update(query.Tables, null, [], null,
            [new ProjectionExpression(value, VALUE)], query.Orderings, null, query.Limit);
        SqlExpression one = sql.ApplyDefaultTypeMapping(sql.Constant(1));
        LeftJoinExpression join = new LeftJoinExpression(first.WithAlias(FIRST), sql.Equal(one, one));
        ColumnExpression projected = new ColumnExpression(VALUE, FIRST, value.Type, value.TypeMapping, nullable: true);
        SqlExpression match = sql.OrElse(sql.Equal(column, projected), sql.AndAlso(sql.IsNull(column), sql.IsNull(projected)));
        return select.Update([.. select.Tables, join], match, select.GroupBy, select.Having,
            select.Projection, select.Orderings, select.Offset, select.Limit);

        bool Local(ColumnExpression input) => input.TableAlias == alias || input.TableAlias == joined.Alias;
    }

    private static bool UsesAlias(TableExpressionBase source)
        => string.Equals(source is JoinExpressionBase join ? join.Table.Alias : source.Alias, FIRST, StringComparison.OrdinalIgnoreCase);
}
