#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Query.Sql.Internal;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>Partitions paged, grouped and distinct collections by the equality keys of their parent.</summary>
    internal static class OpenEdgePagedApply
    {
        private const string PAGE_ALIAS = "oe_page";
        private const string POSITION = "oe_position";

        internal static SelectExpression Rewrite(
            SelectExpression select, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
        {
            select = OpenEdgeJsonDistinctPage.Rewrite(select, sql, mappings);
            if (OpenEdgeJsonPage.ProjectAfterJoin(select, sql) is { Tables: [_, OuterApplyExpression apply] } lifted
                && IsIndependent(apply.Table))
            {
                select = lifted;
            }

            SelectExpression independent = RewriteIndependentSources(select, sql);
            independent = RewriteFilteredPages(independent, sql);
            SelectExpression rewritten = RewriteChildPage(independent, sql, mappings);
            rewritten = RestrictFirstPair(rewritten);
            bool groupedPair = IsGroupedPagePair(rewritten);
            // OpenEdge can apply a join, filter or new sort before a derived FETCH.
            // Restrict each independent page in its own scope before composing it.
            TableExpressionBase[]? tables = null;
            for (int i = 0; i < rewritten.Tables.Count; i++)
            {
                TableExpressionBase table = rewritten.Tables[i];
                SelectExpression? page = table switch
                {
                    SelectExpression source when rewritten.Predicate != null
                        || rewritten.Tables is [_, InnerJoinExpression or CrossJoinExpression, ..]
                        || ReordersPage(rewritten, source) => source,
                    JoinExpressionBase { Table: SelectExpression source }
                        when table is CrossJoinExpression || select.Tables[i] is InnerJoinExpression or LeftJoinExpression => source,
                    _ => null
                };
                if (page == null || !groupedPair && !IsOrderedParentPage(page)
                    && !(table is LeftJoinExpression && IsOptionalPage(page)))
                {
                    continue;
                }

                SelectExpression? restricted = CreateWindow(page, page.Predicate, [], null, sql, mappings);
                if (restricted == null)
                {
                    return select;
                }

                tables ??= [.. rewritten.Tables];
                tables[i] = table is JoinExpressionBase join ? join.Update(restricted) : restricted;
            }

            return tables == null
                ? rewritten
                : rewritten.Update(tables, rewritten.Predicate, rewritten.GroupBy, rewritten.Having,
                    rewritten.Projection, rewritten.Orderings, rewritten.Offset, rewritten.Limit);
        }

        internal static InExpression Rewrite(
            InExpression membership, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
        {
            // IN must test membership in the page, not the entire underlying set.
            if (membership.Subquery is not { } page || !IsOrderedParentPage(page))
            {
                return membership;
            }

            SelectExpression? restricted = CreateWindow(page, page.Predicate, [], null, sql, mappings);
            return restricted == null ? membership : membership.Update(membership.Item, restricted);
        }

        private static SelectExpression RestrictFirstPair(SelectExpression select)
        {
            if (select is not
                {
                    Tables: [SelectExpression left, CrossJoinExpression { Table: SelectExpression right } join],
                    Limit: SqlConstantExpression { Value: 1 } first, Offset: null, Predicate: null,
                    IsDistinct: false, GroupBy.Count: 0, Having: null
                }
                || select.Projection.Any(item => item.Expression is not ColumnExpression)
                || select.Orderings.Count != left.Orderings.Count + right.Orderings.Count
                || !MatchesPage(left, 0) || !MatchesPage(right, left.Orderings.Count))
            {
                return select;
            }

            // For two independently ordered pages the first pair consists of
            // the first row of each page. Restrict both before any split-query
            // collection join can change which pair is selected.
            return select.Update([TakeFirst(left), join.Update(TakeFirst(right))], null, [], null,
                select.Projection, select.Alias == null ? select.Orderings : [], null, null);

            bool MatchesPage(SelectExpression page, int start)
            {
                if (page.Limit is not SqlConstantExpression { Value: int and > 0 } || !IsOrderedParentPage(page))
                {
                    return false;
                }

                for (int i = 0; i < page.Orderings.Count; i++)
                {
                    if (!MatchesOrdering(page, i, select.Orderings[start + i]))
                    {
                        return false;
                    }
                }

                return true;
            }

            SelectExpression TakeFirst(SelectExpression page)
                => page.Update(page.Tables, page.Predicate, [], null, page.Projection, page.Orderings, page.Offset, first);
        }

        private static bool MatchesOrdering(SelectExpression page, int index, OrderingExpression outer)
            => page.Orderings[index].IsAscending == outer.IsAscending
                && page.Orderings[index].Expression is ColumnExpression key
                && outer.Expression.Equals(ProjectedColumn(page, key));

        private static bool ReordersPage(SelectExpression outer, SelectExpression page)
        {
            if (outer.Tables.Count != 1 || page is { Offset: null, Limit: null })
            {
                return false;
            }

            // Reverse and Last reverse the order outside a page. A repeated
            // ordering on the same projected keys can keep its original FETCH.
            int length = Math.Min(outer.Orderings.Count, page.Orderings.Count);
            for (int i = 0; i < length; i++)
            {
                if (!MatchesOrdering(page, i, outer.Orderings[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsGroupedPagePair(SelectExpression select)
        {
            // OpenEdge can apply the independent row limits after joining and
            // grouping. Rank both inputs first, keeping each filter in its own scope.
            if (select is not
                {
                    GroupBy: [ColumnExpression key], IsDistinct: false, Having: null, Limit: null, Offset: null,
                    Tables:
                    [
                        SelectExpression first,
                        InnerJoinExpression
                        {
                            Table: SelectExpression second,
                            JoinPredicate: SqlBinaryExpression
                            {
                                OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
                            }
                        }
                    ]
                }
                || !key.Equals(left) && !key.Equals(right)
                || !(left.TableAlias == first.Alias && right.TableAlias == second.Alias
                    || right.TableAlias == first.Alias && left.TableAlias == second.Alias))
            {
                return false;
            }

            return IsOrderedParentPage(first, groupedJoin: true) && IsOrderedParentPage(second, groupedJoin: true);
        }

        private static bool IsOptionalPage(SelectExpression page)
        {
            // A limit on a derived right side must select the page before
            // matching its parents. Sorting on the optional row can leave
            // ties, so rank with the original source key as the last term.
            return page is
                {
                    Tables: [TableExpression, LeftJoinExpression { Table.Alias: { } alias }],
                    IsDistinct: false, GroupBy.Count: 0, Having: null, Projection.Count: > 0,
                    Offset: null or SqlConstantExpression { Value: int and >= 0 },
                    Limit: SqlConstantExpression { Value: int and > 0 }, Orderings.Count: > 0
                }
                && page.Orderings.Any(order => order.Expression is ColumnExpression column && column.TableAlias == alias)
                && IsLocal(page, page, page.Predicate, parent: null);
        }

        private static bool IsOrderedParentPage(SelectExpression parent, bool groupedJoin = false)
        {
            if (parent.Tables is not [TableExpression { Table: ITable { PrimaryKey: { } key } } table]
                || parent.IsDistinct || parent.GroupBy.Count != 0 || parent.Projection.Count == 0
                || parent is { Offset: null, Limit: null }
                || parent.Offset is not (null or SqlConstantExpression { Value: int and >= 0 })
                || parent.Limit is not (null or SqlConstantExpression { Value: int and >= 0 })
                || !IsLocal(parent, parent, parent.Predicate, parent: null))
            {
                return false;
            }

            if (groupedJoin)
            {
                // The grouped result has no row order to preserve. The rank builder
                // uses the complete primary key to break ties within each ordered input.
                return parent.Limit is SqlConstantExpression { Value: int and > 0 } && parent.Orderings.Count > 0;
            }

            // Do not introduce tie-breakers that were absent from the root query.
            return key.Columns.All(keyColumn => parent.Orderings.Any(order => order.Expression is ColumnExpression column
                && column.TableAlias == table.Alias && column.Name == keyColumn.Name));
        }

        private static SelectExpression RewriteFilteredPages(SelectExpression select, ISqlExpressionFactory sql)
        {
            if (select.Tables.Count == 0 || select.Tables[0].Alias is not { } parent)
            {
                return select;
            }

            for (int index = 1; index < select.Tables.Count; index++)
            {
                if (select.Tables[index] is CrossApplyExpression or OuterApplyExpression
                    && select.Tables[index] is JoinExpressionBase
                    {
                        Table: SelectExpression
                        {
                            IsDistinct: false, GroupBy.Count: 0, Having: null,
                            Limit: SqlConstantExpression { Value: int and >= 0 },
                            Offset: null or SqlConstantExpression { Value: int and >= 0 }
                        } page
                    } && IsLocal(page, page, null, parent))
                {
                    select = OpenEdgeFilteredPage.Rewrite(select, page, parent, index, sql);
                }
            }

            return select;
        }

        private static SelectExpression RewriteChildPage(
            SelectExpression select, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
        {
            if (select.Tables is not [TableExpressionBase parent, JoinExpressionBase apply, ..]
                || apply is not (OuterApplyExpression or CrossApplyExpression) || apply.Table is not SelectExpression include
                || parent is not (TableExpression or SelectExpression or SetOperationBase) || parent.Alias is not string parentAlias
                || include.Alias == null || string.Equals(include.Alias, parentAlias, StringComparison.OrdinalIgnoreCase))
            {
                return select;
            }

            // A second navigation can expand the page with a reference or a collection.
            // A grouped or distinct collection can instead be partitioned directly.
            bool grouped = IsGroupedCollection(include);
            SelectExpression page = include;
            if (!grouped && include is { Offset: null, Limit: null })
            {
                if (include.Orderings.Count != 0 || include.Tables is not [SelectExpression nested, ..])
                {
                    return select;
                }

                page = nested;
            }

            if (page.Alias == null || page.Predicate == null
                || page.Tables is not [TableExpression, ..]
                || !grouped && (page.IsDistinct || page is { Offset: null, Limit: null })
                || page.Offset is not (null or SqlConstantExpression { Value: int and >= 0 })
                || page.Limit is not (null or SqlConstantExpression { Value: int and >= 0 }))
            {
                return select;
            }

            List<(ColumnExpression Outer, ColumnExpression Inner)> keys = new List<(ColumnExpression, ColumnExpression)>();
            SqlExpression? filter = ExtractKeys(page.Predicate, parentAlias, keys, sql);
            if (keys.Count == 0 || !IsLocal(include, page, filter, parentAlias))
            {
                return select;
            }

            bool direct = ReferenceEquals(page, include);
            SqlExpression? join = null;
            List<SqlExpression> partitions = new List<SqlExpression>();
            foreach ((ColumnExpression outer, ColumnExpression inner) in keys)
            {
                if (parent is SelectExpression derived && !ProjectsKey(derived, outer.Name)
                    || parent is SetOperationBase set && !ProjectsKey(set.Source1, outer.Name))
                {
                    return select;
                }

                ColumnExpression? includeKey = ProjectedColumn(page, inner);
                if (includeKey == null && direct && HasSource(page, inner.TableAlias))
                {
                    // EF can project just the child identifier when a subsequent join
                    // materializes the collection. Make the correlation key available
                    // to the ON clause without changing the outer result shape.
                    page = AppendKey(page, inner);
                    includeKey = ProjectedColumn(page, inner);
                }

                if (includeKey != null && !direct)
                {
                    // A reference joined after the page may use the foreign key
                    // without projecting it. Carry that key to the parent join.
                    ColumnExpression pageKey = includeKey;
                    includeKey = ProjectedColumn(include, pageKey);
                    if (includeKey == null && !include.IsDistinct && include.GroupBy.Count == 0)
                    {
                        include = AppendKey(include, pageKey);
                        includeKey = ProjectedColumn(include, pageKey);
                    }
                }

                if (includeKey == null)
                {
                    return select;
                }

                SqlExpression match = sql.Equal(outer, includeKey);
                join = join == null ? match : sql.AndAlso(join, match);
                partitions.Add(inner);
            }

            SelectExpression? window = grouped
                ? GroupByParent(page, filter, partitions)
                : CreateWindow(page, filter, partitions, parentAlias, sql, mappings);
            if (window == null || join == null)
            {
                return select;
            }

            // The page must be selected at the original depth. Ranking after the
            // collection join would count repeated children and drop related rows.
            SelectExpression joined = window;
            if (!direct)
            {
                TableExpressionBase[] tables = [.. include.Tables];
                tables[0] = window;
                joined = include.Update(tables, include.Predicate, [], null, include.Projection, [], null, null);
            }

            // Split queries request only actual children (CROSS APPLY). The single-query
            // form must preserve a parent even when no child survives (OUTER APPLY).
            TableExpressionBase[] result = [.. select.Tables];
            result[1] = apply is CrossApplyExpression
                ? new InnerJoinExpression(joined, join)
                : new LeftJoinExpression(joined, join);
            return select.Update(result, select.Predicate, select.GroupBy, select.Having,
                select.Projection, select.Orderings, select.Offset, select.Limit);
        }

        private static SelectExpression RewriteIndependentSources(SelectExpression select, ISqlExpressionFactory sql)
        {
            // EF can keep APPLY after pruning the last outer reference. Preserve the
            // operand and alias in the same position: later joins can still depend on it.
            TableExpressionBase[]? tables = null;
            for (int i = 1; i < select.Tables.Count; i++)
            {
                if (select.Tables[i] is not JoinExpressionBase apply
                    || apply is not (CrossApplyExpression or OuterApplyExpression))
                {
                    continue;
                }

                if (i == 1 && select.Tables[0] is TableExpression parent
                    && OpenEdgeInlineUnion.Rewrite(parent, apply.Table) is { } unique)
                {
                    tables ??= [.. select.Tables];
                    tables[i] = new CrossJoinExpression(unique);
                    continue;
                }

                if (!IsIndependent(apply.Table))
                {
                    continue;
                }

                tables ??= [.. select.Tables];
                if (apply is CrossApplyExpression || apply.Table is ValuesExpression { RowValues.Count: > 0 })
                {
                    tables[i] = new CrossJoinExpression(apply.Table);
                }
                else
                {
                    SqlExpression one = sql.Constant(1);
                    SqlExpression always = sql.Equal(one, one);
                    tables[i] = new LeftJoinExpression(apply.Table, always);
                }
            }

            return tables == null
                ? select
                : select.Update(tables, select.Predicate, select.GroupBy, select.Having,
                    select.Projection, select.Orderings, select.Offset, select.Limit);
        }

        private static bool IsIndependent(TableExpressionBase table)
            => table is TableExpression
                || table is ValuesExpression { RowValues: { Count: > 0 } rows }
                && rows.All(row => row.Values.All(IsIndependentValue))
                || table is SelectExpression { Alias: not null, Tables: [TableExpression, ..] } child
                && (child.Orderings.Count == 0 || child.Limit != null || child.Offset != null)
                && IsLocal(child, child, child.Predicate, parent: null);

        private static bool IsIndependentValue(SqlExpression value)
            => value is SqlConstantExpression or SqlParameterExpression
                || value is SqlUnaryExpression { OperatorType: ExpressionType.Convert } cast && IsIndependentValue(cast.Operand);

        private static bool IsGroupedCollection(SelectExpression select)
            => select is { Tables: [TableExpression], Offset: null, Limit: null, Orderings.Count: 0, Having: null }
                && (select.IsDistinct || select.GroupBy.Count > 0);

        private static SelectExpression GroupByParent(
            SelectExpression source, SqlExpression? filter, List<SqlExpression> partitions)
        {
            // The added keys are constant for each original invocation of the child
            // query. DISTINCT already sees them in the projection. Explicit groups
            // also need them in GROUP BY so equal values from different parents
            // cannot collapse into the same group.
            List<SqlExpression> groups = [.. source.GroupBy];
            if (groups.Count > 0)
            {
                foreach (SqlExpression key in partitions)
                {
                    if (!groups.Contains(key))
                    {
                        groups.Add(key);
                    }
                }
            }

            return source.Update(source.Tables, filter, groups, null, source.Projection, [], null, null);
        }

        private static bool HasSource(SelectExpression select, string alias)
            => select.Tables.Any(source => source is JoinExpressionBase join
                ? join.Table.Alias == alias
                : source.Alias == alias);

        private static SelectExpression AppendKey(SelectExpression page, ColumnExpression column)
        {
            int suffix = 0;
            string name;
            do
            {
                name = "oe_key" + suffix.ToString(CultureInfo.InvariantCulture);
                suffix++;
            }
            while (page.Projection.Any(item => string.Equals(item.Alias, name, StringComparison.OrdinalIgnoreCase)));

            ProjectionExpression key = new ProjectionExpression(column, name);
            return page.Update(page.Tables, page.Predicate, page.GroupBy, page.Having, [.. page.Projection, key],
                page.Orderings, page.Offset, page.Limit);
        }

        private static bool ProjectsKey(SelectExpression parent, string name)
        {
            bool found = false;
            foreach (ProjectionExpression projection in parent.Projection)
            {
                if (string.Equals(projection.Alias, name, StringComparison.OrdinalIgnoreCase))
                {
                    if (found || projection.Alias != name)
                    {
                        return false;
                    }

                    found = true;
                }
            }

            return found;
        }

        private static SqlExpression? ExtractKeys(SqlExpression predicate, string parent,
            List<(ColumnExpression Outer, ColumnExpression Inner)> keys, ISqlExpressionFactory sql)
        {
            if (predicate is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } conjunction)
            {
                SqlExpression? left = ExtractKeys(conjunction.Left, parent, keys, sql);
                SqlExpression? right = ExtractKeys(conjunction.Right, parent, keys, sql);
                return left == null ? right : right == null ? left : sql.AndAlso(left, right);
            }

            if (predicate is SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal, Left: ColumnExpression first, Right: ColumnExpression second
                } && (first.TableAlias == parent) != (second.TableAlias == parent))
            {
                keys.Add(first.TableAlias == parent ? (first, second) : (second, first));
                return null;
            }

            return predicate;
        }

        private static ColumnExpression? ProjectedColumn(SelectExpression select, ColumnExpression column)
        {
            if (select.Alias != null)
            {
                foreach (ProjectionExpression projection in select.Projection)
                {
                    if (projection.Expression is ColumnExpression projected
                        && projected.Name == column.Name && projected.TableAlias == column.TableAlias)
                    {
                        return new ColumnExpression(projection.Alias, select.Alias, projected.Type,
                            projected.TypeMapping, projected.IsNullable);
                    }
                }
            }

            return null;
        }

        private static SelectExpression? CreateWindow(SelectExpression page, SqlExpression? filter,
            List<SqlExpression> partitions, string? parent, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
        {
            // Parent columns are constant within each page. For an otherwise unordered
            // page the rank builder uses the complete primary keys to break every tie.
            List<OrderingExpression> orderings = page.Orderings
                .Where(order => order.Expression is not ColumnExpression column || column.TableAlias != parent)
                .ToList();
            if (orderings.Count == 0)
            {
                SqlExpression constant = sql.Fragment("(SELECT 1)");
                orderings.Add(new OrderingExpression(constant, ascending: true));
            }

            RelationalTypeMapping number = mappings.GetMapping(typeof(long));
            RowNumberExpression row = new RowNumberExpression(partitions, orderings, number);
            ProjectionExpression position = new ProjectionExpression(row, POSITION);
            SelectExpression ranked = page.Update(page.Tables, filter, [], null, [.. page.Projection, position], [], null, null);
            RelationalTypeMapping boolean = mappings.GetMapping(typeof(bool));
            OpenEdgeRowNumberPredicate check = new OpenEdgeRowNumberPredicate(boolean);
            if (check.Create(ranked, row) == null)
            {
                return null;
            }

            ColumnExpression ordinal = new ColumnExpression(POSITION, PAGE_ALIAS, typeof(long), number, nullable: false);
            SqlExpression? bounds = null;
            long skipped = 0;
            bool sensitive = false;
            if (page.Offset is SqlConstantExpression { Value: int offset } start)
            {
                skipped = offset;
                sensitive = start.IsSensitive;
                SqlExpression lower = sql.Constant(skipped, sensitive, number);
                bounds = sql.GreaterThan(ordinal, lower);
            }

            if (page.Limit is SqlConstantExpression { Value: int limit } count)
            {
                SqlExpression upper = sql.Constant(skipped + limit, sensitive || count.IsSensitive, number);
                SqlExpression end = sql.LessThanOrEqual(ordinal, upper);
                bounds = bounds == null ? end : sql.AndAlso(bounds, end);
            }

            List<ProjectionExpression> projections = new List<ProjectionExpression>();
            foreach (ProjectionExpression projection in page.Projection)
            {
                SqlExpression source = projection.Expression;
                ColumnExpression item = new ColumnExpression(projection.Alias, PAGE_ALIAS, source.Type,
                    source.TypeMapping, nullable: source is not ColumnExpression { IsNullable: false });
                projections.Add(projection.Update(item));
            }

            TableExpressionBase numbered = ranked.WithAlias(PAGE_ALIAS);
            return page.Update([numbered], bounds, [], null, projections, [], null, null);
        }

        private static bool IsLocal(SelectExpression select, SelectExpression page, SqlExpression? filter, string? parent)
        {
            bool grouped = ReferenceEquals(select, page) && IsGroupedCollection(select);
            if (select.Having != null || select.GroupBy.Count != 0 && !grouped)
            {
                return false;
            }

            // Validate each scope independently, including ON predicates and filters
            // inside the second collection. Any remaining outer reference still needs APPLY.
            HashSet<string> aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TableExpressionBase source in select.Tables)
            {
                TableExpressionBase table = source is JoinExpressionBase join ? join.Table : source;
                if (table.Alias == null || table.Alias == parent || !aliases.Add(table.Alias)
                    || table is not (TableExpression or SelectExpression)
                    || table is SelectExpression nested && !IsLocal(nested, page, filter, parent)
                    || source is JoinExpressionBase and not (InnerJoinExpression or LeftJoinExpression)
                    || source is PredicateJoinExpressionBase on && !IsLocal(on.JoinPredicate, aliases))
                {
                    return false;
                }
            }

            if (select.GroupBy.Any(group => group is not ColumnExpression column || !aliases.Contains(column.TableAlias)))
            {
                return false;
            }

            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { POSITION };
            foreach (ProjectionExpression projection in select.Projection)
            {
                // A scalar aggregate without GROUP BY returns one row even for empty
                // input, so a join cannot preserve its empty-set behavior.
                bool count = select.GroupBy.Count > 0 && projection.Expression is SqlFunctionExpression
                {
                    IsBuiltIn: true, Instance: null, Name: "COUNT", Arguments: [SqlFragmentExpression { Sql: "*" }]
                };
                // FirstOrDefault over an independent document also projects a presence
                // marker. Keep it inside the page so a missing row still yields NULL.
                bool localProjection = parent == null && IsLocal(projection.Expression, aliases)
                    || !ReferenceEquals(select, page) && projection.Expression is CaseExpression
                    {
                        Operand: null, WhenClauses: [{ Test: { } test, Result: SqlConstantExpression }],
                        ElseResult: SqlConstantExpression
                    } && IsLocal(test, aliases);
                if (projection.Alias.Length == 0 || !names.Add(projection.Alias)
                    || !count && !localProjection && !IsLocalColumn(projection.Expression, aliases))
                {
                    return false;
                }
            }

            foreach (OrderingExpression ordering in select.Orderings)
            {
                if (ReferenceEquals(select, page) && ordering.Expression is ColumnExpression column && column.TableAlias == parent)
                {
                    continue;
                }

                if (!IsLocalColumn(ordering.Expression, aliases))
                {
                    return false;
                }
            }

            SqlExpression? predicate = ReferenceEquals(select, page) ? filter : select.Predicate;
            return IsLocal(predicate, aliases) && IsLocal(select.Limit, aliases) && IsLocal(select.Offset, aliases);
        }

        private static bool IsLocalColumn(SqlExpression expression, HashSet<string> aliases)
        {
            // Shared-table dependents use CASE to mark an absent entity. Preserve that
            // projection as nullable. The ranking helper independently checks whether
            // the page predicate proves the guard before ordering by the underlying key.
            if (expression is CaseExpression
                {
                    Operand: null,
                    WhenClauses: [CaseWhenClause clause],
                    ElseResult: null or SqlConstantExpression { Value: null }
                } && IsLocal(clause.Test, aliases))
            {
                expression = clause.Result;
            }

            return expression is ColumnExpression column && aliases.Contains(column.TableAlias);
        }

        private static bool IsLocal(SqlExpression? expression, HashSet<string> aliases)
            => expression switch
            {
                null or SqlConstantExpression or SqlParameterExpression => true,
                ColumnExpression column => aliases.Contains(column.TableAlias),
                JsonScalarExpression { Path.Count: 0 } document => IsLocal(document.Json, aliases),
                InExpression { Subquery: null, Item: ColumnExpression column, Values: { } values }
                    => aliases.Contains(column.TableAlias) && values.All(value => value is SqlConstantExpression or SqlParameterExpression),
                CaseExpression guarded => IsLocalColumn(guarded, aliases),
                SqlBinaryExpression binary => IsLocal(binary.Left, aliases) && IsLocal(binary.Right, aliases),
                SqlUnaryExpression unary => IsLocal(unary.Operand, aliases),
                _ => false
            };
    }
}
