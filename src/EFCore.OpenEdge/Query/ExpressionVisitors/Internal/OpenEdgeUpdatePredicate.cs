#nullable enable

using System;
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
            if (select.Tables.Count < 2 || select.Tables[0] is not TableExpression first
                || select.IsDistinct || select.GroupBy.Count != 0 || select.Having != null
                || select.Orderings.Count != 0 || select.Projection.Count != 0
                || select.Offset != null || select.Limit != null)
            {
                return update;
            }

            string alias = update.Table.Alias;
            List<TableExpressionBase> sources = new List<TableExpressionBase>(select.Tables.Count - 1);
            SqlExpression? match = select.Predicate;
            SelectExpression? page = null;
            if (select.Tables is [_, InnerJoinExpression join])
            {
                // EF uses this join to target the keys selected by a paged or filtered query.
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

                if (source is SelectExpression candidate && SelectsTargetRow(candidate, update.Table, join.JoinPredicate))
                {
                    page = candidate;
                }

                sources.Add(source);
                match = match == null ? join.JoinPredicate : sql.AndAlso(join.JoinPredicate, match);
            }
            else if (first.Alias != alias || !CollectSources(update, sources, ref match, sql))
            {
                return update;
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

            SelectExpression candidates = select.Update(sources, match, [], null, [], [], null, null);
            SqlExpression predicate = sql.Exists(candidates);
            SelectExpression target = select.Update([update.Table], predicate, [], null, [], [], null, null);
            return update.Update(target, setters);
        }

        private static bool CollectSources(
            UpdateExpression update,
            List<TableExpressionBase> sources,
            ref SqlExpression? match,
            ISqlExpressionFactory sql)
        {
            // For target-only setters a row is updated once if any combination of sources
            // matches. Keep all inner join conditions in the same EXISTS so they must hold
            // for the same rows. Moving outer joins or APPLY would change that guarantee.
            HashSet<string> aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { update.Table.Alias };
            foreach (TableExpressionBase table in update.SelectExpression.Tables.Skip(1))
            {
                if (table is not JoinExpressionBase join || join is not (InnerJoinExpression or CrossJoinExpression)
                    || join.Table.Alias is not string alias || !aliases.Add(alias)
                    || string.Equals(alias, update.Table.Name, StringComparison.OrdinalIgnoreCase)
                    || !IsIndependentSource(join.Table, update.Table.Alias))
                {
                    return false;
                }

                if (join is InnerJoinExpression inner)
                {
                    if (!InScope(inner.JoinPredicate, aliases))
                    {
                        return false;
                    }

                    match = match == null ? inner.JoinPredicate : sql.AndAlso(inner.JoinPredicate, match);
                }

                sources.Add(sources.Count == 0 ? join.Table : new CrossJoinExpression(join.Table));
            }

            return InScope(update.SelectExpression.Predicate, aliases);
        }

        private static bool IsIndependentSource(TableExpressionBase source, string targetAlias)
        {
            if (source is TableExpression)
            {
                return true;
            }

            // EF can push a source filter into a derived table before a CROSS JOIN.
            if (source is not SelectExpression
                {
                    Tables: [TableExpression table], IsDistinct: false, GroupBy.Count: 0, Having: null,
                    Limit: null, Offset: null, Orderings.Count: 0
                } select || table.Alias == targetAlias)
            {
                return false;
            }

            HashSet<string> aliases = new HashSet<string> { table.Alias };
            return InScope(select.Predicate, aliases) && select.Projection.All(item => InScope(item.Expression, aliases));
        }

        private static bool InScope(SqlExpression? expression, HashSet<string> aliases)
            => expression switch
            {
                null or SqlParameterExpression or SqlConstantExpression => true,
                ColumnExpression column => aliases.Contains(column.TableAlias),
                SqlUnaryExpression unary => InScope(unary.Operand, aliases),
                SqlBinaryExpression binary => InScope(binary.Left, aliases) && InScope(binary.Right, aliases),
                LikeExpression like => InScope(like.Match, aliases) && InScope(like.Pattern, aliases)
                    && InScope(like.EscapeChar, aliases),
                SqlFunctionExpression { IsBuiltIn: true, Instance: null, Arguments: { } arguments }
                    => arguments.All(argument => InScope(argument, aliases)),
                _ => false
            };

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
                SqlFunctionExpression { IsBuiltIn: true, Instance: null, Arguments: { Count: > 0 } arguments } function
                    => BindFunction(function, arguments, alias, page),
                _ => null
            };

        private static SqlExpression? BindFunction(
            SqlFunctionExpression function,
            IReadOnlyList<SqlExpression> arguments,
            string alias,
            SelectExpression? page)
        {
            SqlExpression[] bound = new SqlExpression[arguments.Count];
            for (int i = 0; i < arguments.Count; i++)
            {
                if (BindToTarget(arguments[i], alias, page) is not { } argument)
                {
                    return null;
                }

                bound[i] = argument;
            }

            return function.Update(null, bound);
        }
    }
}
