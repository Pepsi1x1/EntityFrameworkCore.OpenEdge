#nullable enable

using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Uses a group's own key for joins to a navigation of its first member.</summary>
internal static class OpenEdgeGroupedKey
{
    internal static SelectExpression Rewrite(SelectExpression select)
    {
        if (select.Tables is not
            [
                SelectExpression
                {
                    Alias: { } alias, Tables: [TableExpression { Table: ITable source } table],
                    GroupBy: [ColumnExpression key], Projection: [ProjectionExpression projection]
                },
                PredicateJoinExpressionBase { JoinPredicate: SqlBinaryExpression { OperatorType: ExpressionType.Equal } equality } join,
                ..
            ]
            || key.TableAlias != table.Alias || !key.Equals(projection.Expression) || projection.Alias.Length == 0)
        {
            return select;
        }

        bool first = equality.Left is ScalarSubqueryExpression;
        if ((first ? equality.Left : equality.Right) is not ScalarSubqueryExpression scalar
            || (first ? equality.Right : equality.Left) is not ColumnExpression other)
        {
            return select;
        }

        // Every group has a witness in the original table. If the only filter
        // matches its grouping column, every possible first row has the same key.
        // A further child filter could make the scalar empty, so leave it intact.
        SelectExpression child = scalar.Subquery;
        if (child.Tables is not [TableExpression candidate] || !ReferenceEquals(source, candidate.Table)
            || candidate.Alias == alias || child.GroupBy.Count != 0 || child.Having != null || child.IsDistinct
            || child.Limit is not SqlConstantExpression { Value: 1 } || child.Offset != null
            || child.Projection is not [{ Expression: ColumnExpression value }]
            || value.TableAlias != candidate.Alias || value.Name != key.Name || value.Type != key.Type
            || child.Orderings.Any(order => order.Expression is not ColumnExpression column || column.TableAlias != candidate.Alias)
            || MatchKey(child.Predicate, value) is not { } parent
            || parent.TableAlias != alias || parent.Name != projection.Alias || parent.Type != key.Type)
        {
            return select;
        }

        SqlBinaryExpression comparison = first ? equality.Update(parent, other) : equality.Update(other, parent);
        TableExpressionBase[] tables = [.. select.Tables];
        tables[1] = join.Update(join.Table, comparison);
        return select.Update(tables, select.Predicate, select.GroupBy, select.Having,
            select.Projection, select.Orderings, select.Offset, select.Limit);
    }

    internal static ColumnExpression? MatchKey(SqlExpression? predicate, ColumnExpression value)
    {
        if (predicate is SqlBinaryExpression
            {
                OperatorType: ExpressionType.OrElse,
                Left: SqlBinaryExpression { OperatorType: ExpressionType.Equal, Left: ColumnExpression a, Right: ColumnExpression b } equal,
                Right: SqlBinaryExpression
                {
                    OperatorType: ExpressionType.AndAlso,
                    Left: SqlUnaryExpression { OperatorType: ExpressionType.Equal, Operand: ColumnExpression x },
                    Right: SqlUnaryExpression { OperatorType: ExpressionType.Equal, Operand: ColumnExpression y }
                }
            } && (a.Equals(x) && b.Equals(y) || a.Equals(y) && b.Equals(x)))
        {
            predicate = equal;
        }

        if (predicate is not SqlBinaryExpression
            {
                OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
            })
        {
            return null;
        }

        if (left.Equals(value))
        {
            return right;
        }

        return right.Equals(value) ? left : null;
    }
}
