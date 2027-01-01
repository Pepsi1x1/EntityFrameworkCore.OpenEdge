#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>Restricts an update through a correlated source without UPDATE FROM syntax.</summary>
    internal static class OpenEdgeUpdatePredicate
    {
        internal static UpdateExpression Rewrite(UpdateExpression update, ISqlExpressionFactory sql)
        {
            SelectExpression select = update.SelectExpression;
            if (select.Tables is not [TableExpression first, InnerJoinExpression join]
                || select.IsDistinct || select.GroupBy.Count != 0 || select.Having != null
                || select.Orderings.Count != 0 || select.Projection.Count != 0
                || select.Offset != null || select.Limit != null)
            {
                return update;
            }

            // EF uses this join to target the keys selected by a paged or filtered query.
            string alias = update.Table.Alias;
            TableExpressionBase source;
            if (first.Alias == alias)
            {
                source = join.Table;
            }
            else if (join.Table.Alias == alias)
            {
                source = first;
            }
            else
            {
                return update;
            }

            SelectExpression? page = source as SelectExpression;
            if (page != null && !SelectsTargetRow(page, update.Table, join.JoinPredicate))
            {
                page = null;
            }

            List<ColumnValueSetter> setters = new List<ColumnValueSetter>(update.ColumnValueSetters.Count);
            foreach (ColumnValueSetter setter in update.ColumnValueSetters)
            {
                SqlExpression? value = BindToTarget(setter.Value, alias, page);
                if (value == null)
                {
                    return update;
                }

                setters.Add(new ColumnValueSetter(setter.Column, value));
            }

            SqlExpression match = select.Predicate == null
                ? join.JoinPredicate
                : sql.AndAlso(join.JoinPredicate, select.Predicate);
            SelectExpression candidates = select.Update([source], match, [], null, [], [], null, null);
            SqlExpression predicate = sql.Exists(candidates);
            SelectExpression target = select.Update([update.Table], predicate, [], null, [], [], null, null);
            return update.Update(target, setters);
        }

        // A self-join on arbitrary columns can read a different row. Only substitute
        // projected values when the join matches every component of the primary key.
        private static bool SelectsTargetRow(SelectExpression page, TableExpression target, SqlExpression predicate)
            => page.Tables is [TableExpression table] && table.Table == target.Table
                && target.Table is ITable { PrimaryKey: { } key }
                && key.Columns.All(column => MatchesKey(predicate, target.Alias, page, column.Name));

        private static bool MatchesKey(SqlExpression predicate, string alias, SelectExpression page, string name)
            => predicate switch
            {
                SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } andAlso
                    => MatchesKey(andAlso.Left, alias, page, name) || MatchesKey(andAlso.Right, alias, page, name),
                SqlBinaryExpression { OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right }
                    => left.TableAlias == alias && left.Name == name && ProjectedColumn(right, page)?.Name == name
                    || right.TableAlias == alias && right.Name == name && ProjectedColumn(left, page)?.Name == name,
                _ => false
            };

        private static ColumnExpression? ProjectedColumn(ColumnExpression column, SelectExpression page)
            => column.TableAlias == page.Alias
                && page.Projection.FirstOrDefault(item => item.Alias == column.Name)?.Expression is ColumnExpression source
                && source.TableAlias == page.Tables[0].Alias ? source : null;

        private static SqlExpression? BindToTarget(SqlExpression value, string alias, SelectExpression? page)
            => value switch
            {
                SqlConstantExpression or SqlParameterExpression => value,
                ColumnExpression column when column.TableAlias == alias => column,
                ColumnExpression column when page != null && ProjectedColumn(column, page) is { } source
                    => new ColumnExpression(source.Name, alias, source.Column, column.Type, column.TypeMapping, column.IsNullable),
                SqlUnaryExpression unary when BindToTarget(unary.Operand, alias, page) is { } operand
                    => unary.Update(operand),
                SqlBinaryExpression binary when BindToTarget(binary.Left, alias, page) is { } left
                    && BindToTarget(binary.Right, alias, page) is { } right => binary.Update(left, right),
                _ => null
            };
    }
}
