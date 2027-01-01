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
        // On an unfiltered read/modify/write, OpenEdge can discard the parameter
        // bindings (7528). Detect reads on the right-hand sides only. Every
        // assignment names a column on the left, including plain replacements.
        internal static bool RequiresAllRowsPredicate(UpdateExpression update)
        {
            if (update.SelectExpression.Predicate != null)
            {
                return false;
            }

            SetterInputs inputs = new SetterInputs(update.Table.Alias);
            foreach (ColumnValueSetter setter in update.ColumnValueSetters)
            {
                inputs.Visit(setter.Value);
                if (inputs.ReadsAndBinds)
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class SetterInputs(string alias) : ExpressionVisitor
        {
            private bool _parameter;
            private bool _target;

            internal bool ReadsAndBinds => this._parameter && this._target;

            protected override Expression VisitExtension(Expression node)
            {
                this._parameter |= node is SqlParameterExpression;
                this._target |= node is ColumnExpression column && column.TableAlias == alias;
                return this.ReadsAndBinds ? node : base.VisitExtension(node);
            }
        }

        internal static UpdateExpression Rewrite(UpdateExpression update, ISqlExpressionFactory sql)
        {
            update = OpenEdgeScalarAssignment.Rewrite(update, sql);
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

                if (source is SelectExpression candidate)
                {
                    // EF may retrieve both the key and the old target value in a
                    // derived join. Only its existence matters after key binding.
                    SelectExpression reduced = OpenEdgeExistenceJoin.Reduce(candidate, [], sql);
                    if (SelectsTargetRow(reduced, update.Table, join.JoinPredicate))
                    {
                        page = reduced;
                        source = reduced;
                    }
                }

                sources.Add(source);
                match = match == null ? join.JoinPredicate : sql.AndAlso(join.JoinPredicate, match);
            }
            else if (!CollectSources(update, sources, ref match, sql))
            {
                return update;
            }

            List<ColumnValueSetter> setters = new List<ColumnValueSetter>(update.ColumnValueSetters.Count);
            foreach (ColumnValueSetter setter in update.ColumnValueSetters)
            {
                SqlExpression? value = BindToTarget(setter.Value, alias, page);
                if (value == null && setter.Value is ColumnExpression column
                    && sources is [SelectExpression joined] && column.TableAlias == joined.Alias
                    && IsSingleRow(joined))
                {
                    // A filtered source can return no rows. The EXISTS below
                    // must still guard the write independently of this lookup.
                    ProjectionExpression projection = new ProjectionExpression(column, string.Empty);
                    SelectExpression lookup = select.Update(sources, match, [], null, [projection], [], null, null);
                    value = new ScalarSubqueryExpression(lookup);
                }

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

        private static bool IsSingleRow(SelectExpression select)
            => select.Limit is SqlConstantExpression { Value: 1 }
                || select.Tables is [TableExpression { Table: ITable { PrimaryKey: { } key } } table]
                && select.Predicate != null
                && key.Columns.All(column => IsBound(select.Predicate, table.Alias, column.Name));

        private static bool IsBound(SqlExpression condition, string alias, string name)
            => condition switch
            {
                SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } both
                    => IsBound(both.Left, alias, name) || IsBound(both.Right, alias, name),
                SqlBinaryExpression { OperatorType: ExpressionType.Equal, Left: ColumnExpression column,
                    Right: SqlParameterExpression or SqlConstantExpression }
                    => column.TableAlias == alias && column.Name == name,
                SqlBinaryExpression { OperatorType: ExpressionType.Equal, Right: ColumnExpression column,
                    Left: SqlParameterExpression or SqlConstantExpression }
                    => column.TableAlias == alias && column.Name == name,
                _ => false
            };

        private static bool CollectSources(
            UpdateExpression update,
            List<TableExpressionBase> sources,
            ref SqlExpression? match,
            ISqlExpressionFactory sql)
        {
            // For target-only setters a row is updated once if any combination of sources
            // matches. Keep all inner join conditions in the same EXISTS so they must hold
            // for the same rows. The write target can itself be an inner join
            // when updating a derived type or a required navigation.
            HashSet<string> aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> local = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TableExpressionBase table in update.SelectExpression.Tables)
            {
                TableExpressionBase source = table is JoinExpressionBase join ? join.Table : table;
                if (table is not (TableExpression or InnerJoinExpression or CrossJoinExpression or LeftJoinExpression)
                    || source.Alias is not string alias || !aliases.Add(alias))
                {
                    return false;
                }

                if (table is InnerJoinExpression inner)
                {
                    if (!InScope(inner.JoinPredicate, aliases))
                    {
                        return false;
                    }

                    match = match == null ? inner.JoinPredicate : sql.AndAlso(inner.JoinPredicate, match);
                }

                if (alias == update.Table.Alias)
                {
                    if (table is LeftJoinExpression || source is not TableExpression target || target.Table != update.Table.Table)
                    {
                        return false;
                    }

                    continue;
                }

                if (string.Equals(alias, update.Table.Name, StringComparison.OrdinalIgnoreCase)
                    || !IsIndependentSource(source, update.Table.Alias))
                {
                    return false;
                }

                local.Add(alias);
                if (table is LeftJoinExpression left)
                {
                    // An ON predicate may refer only to tables still inside EXISTS.
                    // Moving a failed match into WHERE would discard the outer row.
                    if (sources.Count == 0 || !InScope(left.JoinPredicate, local))
                    {
                        return false;
                    }

                    sources.Add(left);
                }
                else
                {
                    sources.Add(sources.Count == 0 ? source : new CrossJoinExpression(source));
                }
            }

            return aliases.Contains(update.Table.Alias) && InScope(update.SelectExpression.Predicate, aliases);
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
                    Tables: [TableExpression table, ..], IsDistinct: false, GroupBy.Count: 0, Having: null,
                    Limit: null, Offset: null, Orderings.Count: 0
                } select || table.Alias == targetAlias)
            {
                return false;
            }

            HashSet<string> aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { table.Alias };
            foreach (TableExpressionBase item in select.Tables.Skip(1))
            {
                if (item is not PredicateJoinExpressionBase { Table: TableExpression joined } predicateJoin
                    || item is not (InnerJoinExpression or LeftJoinExpression)
                    || joined.Alias == targetAlias || !aliases.Add(joined.Alias)
                    || !InScope(predicateJoin.JoinPredicate, aliases))
                {
                    return false;
                }
            }

            return InScope(select.Predicate, aliases) && select.Projection.All(item => InScope(item.Expression, aliases));
        }

        private static bool InScope(SqlExpression? expression, HashSet<string> aliases)
            => expression switch
            {
                null or SqlParameterExpression or SqlConstantExpression => true,
                ColumnExpression column => aliases.Contains(column.TableAlias),
                ExistsExpression { Subquery: { Tables: [TableExpression table], GroupBy.Count: 0, Having: null,
                    Limit: null, Offset: null, Projection.Count: 0, Orderings.Count: 0 } query }
                    => InScope(query.Predicate, new HashSet<string>(aliases, aliases.Comparer) { table.Alias }),
                SqlUnaryExpression unary => InScope(unary.Operand, aliases),
                SqlBinaryExpression binary => InScope(binary.Left, aliases) && InScope(binary.Right, aliases),
                CaseExpression conditional => InScope(conditional.Operand, aliases)
                    && conditional.WhenClauses.All(clause => InScope(clause.Test, aliases) && InScope(clause.Result, aliases))
                    && InScope(conditional.ElseResult, aliases),
                InExpression { Values: { } values } membership => InScope(membership.Item, aliases)
                    && values.All(value => InScope(value, aliases)),
                LikeExpression like => InScope(like.Match, aliases) && InScope(like.Pattern, aliases)
                    && InScope(like.EscapeChar, aliases),
                SqlFunctionExpression { IsBuiltIn: true, Instance: null, Arguments: { } arguments }
                    => arguments.All(argument => InScope(argument, aliases)),
                _ => false
            };

        // A self-join on arbitrary columns can read a different row. Only substitute
        // projected values when the join matches every component of the primary key.
        private static bool SelectsTargetRow(SelectExpression page, TableExpression target, SqlExpression predicate)
            => ReadsTarget(page, target)
                && target.Table is ITable { PrimaryKey: { } key }
                && key.Columns.All(column => MatchesKey(predicate, target.Alias, page, column.Name));

        // OpenEdge can apply a join before FETCH. The paging translation
        // introduces a derived table holding the original row and its rank.
        private static bool ReadsTarget(SelectExpression page, TableExpression target)
            => page.Tables switch
            {
                [SelectExpression inner] => ReadsTarget(inner, target),
                [TableExpression table, ..] => table.Table == target.Table
                    && page.Tables.Skip(1).All(source => source is CrossJoinExpression or InnerJoinExpression or LeftJoinExpression),
                _ => false
            };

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
        {
            if (column.TableAlias != page.Alias
                || page.Projection.FirstOrDefault(item => item.Alias == column.Name)?.Expression is not ColumnExpression source
                || source.TableAlias != page.Tables[0].Alias)
            {
                return null;
            }

            return page.Tables[0] is SelectExpression inner ? ProjectedColumn(source, inner) : source;
        }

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
                CaseExpression conditional => BindCase(conditional, alias, page),
                SqlFunctionExpression { IsBuiltIn: true, Instance: null, Arguments: { Count: > 0 } arguments } function
                    => BindFunction(function, arguments, alias, page),
                _ => null
            };

        private static SqlExpression? BindCase(CaseExpression conditional, string alias, SelectExpression? page)
        {
            SqlExpression? operand = conditional.Operand == null ? null : BindToTarget(conditional.Operand, alias, page);
            SqlExpression? fallback = conditional.ElseResult == null ? null : BindToTarget(conditional.ElseResult, alias, page);
            if (conditional.Operand != null && operand == null || conditional.ElseResult != null && fallback == null)
            {
                return null;
            }

            List<CaseWhenClause> clauses = [];
            foreach (CaseWhenClause clause in conditional.WhenClauses)
            {
                if (BindToTarget(clause.Test, alias, page) is not { } test
                    || BindToTarget(clause.Result, alias, page) is not { } result)
                {
                    return null;
                }

                clauses.Add(new CaseWhenClause(test, result));
            }

            return conditional.Update(operand, clauses, fallback);
        }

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
