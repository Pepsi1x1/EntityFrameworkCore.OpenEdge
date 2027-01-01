#nullable enable

using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Query.Sql.Internal;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>Pages a correlated collection before joining the collections included beneath it.</summary>
    internal static class OpenEdgePagedApply
    {
        private const string PAGE_ALIAS = "oe_page";
        private const string POSITION = "oe_position";

        internal static SelectExpression Rewrite(
            SelectExpression select, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
        {
            if (select.Tables is not [TableExpressionBase parent, OuterApplyExpression { Table: SelectExpression include }]
                || parent is not (TableExpression or SelectExpression) || parent.Alias is not string parentAlias
                || include.Alias == null || string.Equals(include.Alias, parentAlias, StringComparison.OrdinalIgnoreCase))
            {
                return select;
            }

            // A second navigation can expand the page with a reference or a collection.
            // Otherwise the APPLY operand is itself the ordered page.
            SelectExpression page = include;
            if (include is { Offset: null, Limit: null })
            {
                if (include.Orderings.Count != 0
                    || include.Tables is not [SelectExpression nested, InnerJoinExpression or LeftJoinExpression, ..])
                {
                    return select;
                }

                page = nested;
            }

            if (page.Alias == null || page.Predicate == null || page.Orderings.Count == 0
                || page.Tables is not [TableExpression, ..]
                || page is { Offset: null, Limit: null }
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

            SqlExpression? join = null;
            List<SqlExpression> partitions = new List<SqlExpression>();
            foreach ((ColumnExpression outer, ColumnExpression inner) in keys)
            {
                if (parent is SelectExpression derived && !ProjectsKey(derived, outer.Name))
                {
                    return select;
                }

                ColumnExpression? includeKey = ProjectedColumn(page, inner);
                if (includeKey != null && !ReferenceEquals(page, include))
                {
                    includeKey = ProjectedColumn(include, includeKey);
                }

                if (includeKey == null)
                {
                    return select;
                }

                SqlExpression match = sql.Equal(outer, includeKey);
                join = join == null ? match : sql.AndAlso(join, match);
                partitions.Add(inner);
            }

            SelectExpression? window = CreateWindow(page, filter, partitions, sql, mappings);
            if (window == null || join == null)
            {
                return select;
            }

            // The page must be selected at the original depth. Ranking after the
            // collection join would count repeated children and drop related rows.
            SelectExpression joined = window;
            if (!ReferenceEquals(page, include))
            {
                TableExpressionBase[] tables = [.. include.Tables];
                tables[0] = window;
                joined = include.Update(tables, include.Predicate, [], null, include.Projection, [], null, null);
            }

            LeftJoinExpression left = new LeftJoinExpression(joined, join);
            return select.Update([parent, left], select.Predicate, select.GroupBy, select.Having,
                select.Projection, select.Orderings, select.Offset, select.Limit);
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
            List<SqlExpression> partitions, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
        {
            RelationalTypeMapping number = mappings.GetMapping(typeof(long));
            RowNumberExpression row = new RowNumberExpression(partitions, page.Orderings, number);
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

        private static bool IsLocal(SelectExpression select, SelectExpression page, SqlExpression? filter, string parent)
        {
            if (select.IsDistinct || select.GroupBy.Count != 0 || select.Having != null)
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

            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { POSITION };
            foreach (ProjectionExpression projection in select.Projection)
            {
                if (!IsLocalColumn(projection.Expression, aliases)
                    || projection.Alias.Length == 0 || !names.Add(projection.Alias))
                {
                    return false;
                }
            }

            foreach (OrderingExpression ordering in select.Orderings)
            {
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
                SqlBinaryExpression binary => IsLocal(binary.Left, aliases) && IsLocal(binary.Right, aliases),
                SqlUnaryExpression unary => IsLocal(unary.Operand, aliases),
                _ => false
            };
    }
}
