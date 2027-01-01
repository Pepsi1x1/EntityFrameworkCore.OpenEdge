#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>Resolves predicate and subquery sort keys through their one-based SELECT positions.</summary>
    internal static class OpenEdgeOrdering
    {
        internal static Expression Rewrite(Expression query, ISqlExpressionFactory sql)
            => query switch
            {
                SelectExpression select => RewriteSelect(select, sql),
                ShapedQueryExpression { QueryExpression: SelectExpression select } shaped =>
                    shaped.Update(RewriteSelect(select, sql), shaped.ShaperExpression),
                _ => query
            };

        private static SelectExpression RewriteSelect(SelectExpression select, ISqlExpressionFactory sql)
        {
            select = OrderByFirstChild(select, sql);

            // Only FROM sources can acquire another column without changing a scalar,
            // IN, EXISTS or set-operation operand. Parent projections name their columns.
            TableExpressionBase[]? tables = null;
            bool canAppend = select.Projection.Count > 0 && !select.IsDistinct && select.GroupBy.Count == 0;
            for (int i = 0; i < select.Tables.Count; i++)
            {
                TableExpressionBase source = select.Tables[i];
                TableExpressionBase table = source is JoinExpressionBase join ? join.Table : source;
                if (table is SetOperationBase)
                {
                    canAppend = false;
                }

                if (table is not SelectExpression derived || source is OuterApplyExpression or CrossApplyExpression
                    || !HasNamedColumns(derived))
                {
                    continue;
                }

                SelectExpression rewritten = RewriteSelect(derived, sql);
                if (rewritten != derived)
                {
                    tables ??= [.. select.Tables];
                    tables[i] = source is JoinExpressionBase joined ? joined.Update(rewritten) : rewritten;
                }
            }

            List<ProjectionExpression>? projections = null;
            List<OrderingExpression>? orderings = null;
            for (int i = 0; i < select.Orderings.Count; i++)
            {
                OrderingExpression ordering = select.Orderings[i];
                SqlExpression key = ordering.Expression;
                if (key is SqlConstantExpression or SqlParameterExpression or SqlFragmentExpression { Sql: "(SELECT 1)" })
                {
                    // EF renders constant paging orderings as (SELECT 1). All rows
                    // compare equal, and OpenEdge permits OFFSET without ORDER BY.
                    orderings ??= select.Orderings.Take(i).ToList();
                    continue;
                }

                // OpenEdge requires a scalar sort key. The projection generator turns
                // predicates into CASE expressions and preserves nullability of BIT columns.
                if (OpenEdgeSearchCondition.IsPredicate(key) || ContainsScalarSubquery(key))
                {
                    int position = FindPosition(projections ?? select.Projection, key);
                    if (position == 0 && canAppend)
                    {
                        // Keep every existing materializer ordinal. The regular projection
                        // visitor will also handle parameters and sensitive logging here.
                        projections ??= [.. select.Projection];
                        string alias = CreateAlias(projections);
                        projections.Add(new ProjectionExpression(key, alias));
                        position = projections.Count;
                    }

                    if (position != 0)
                    {
                        orderings ??= select.Orderings.Take(i).ToList();
                        string ordinal = position.ToString(CultureInfo.InvariantCulture);
                        ordering = ordering.Update(sql.Fragment(ordinal));
                    }
                }

                orderings?.Add(ordering);
            }

            orderings ??= CompleteKeyOrder(select);
            if (tables == null && orderings == null)
            {
                return select;
            }

            return select.Update(tables ?? select.Tables, select.Predicate, select.GroupBy, select.Having,
                projections ?? select.Projection, orderings ?? select.Orderings, select.Offset, select.Limit);
        }

        private static SelectExpression OrderByFirstChild(SelectExpression select, ISqlExpressionFactory sql)
        {
            if (select is not
                {
                    Alias: null, Tables: [TableExpression { Table: ITable { PrimaryKey: { } key } } table],
                    Orderings: [{ Expression: ScalarSubqueryExpression scalar } order],
                    IsDistinct: false, GroupBy.Count: 0, Offset: null, Limit: null
                }
                || !OpenEdgeOrderedScalar.IsUnorderedFirstChild(scalar.Subquery)
                || scalar.Subquery.Projection[0].Expression is not ColumnExpression { IsNullable: false })
            {
                return select;
            }

            // OpenEdge sorts NULL last. A required child column is null exactly
            // when no child exists. Sort that bucket first for ascending LINQ
            // order, then compare values and break ties by the projected parent key.
            SelectExpression child = scalar.Subquery;
            SelectExpression candidates = child.Update(child.Tables, child.Predicate, [], null, [], [], null, null);
            OrderingExpression present = new OrderingExpression(sql.Exists(candidates), order.IsAscending);
            List<OrderingExpression> orderings = [present, order];
            foreach (IColumn part in key.Columns)
            {
                ColumnExpression? column = ProjectedColumn(select, table, part);
                if (column == null)
                {
                    return select;
                }

                orderings.Add(new OrderingExpression(column, ascending: true));
            }

            return select.Update(select.Tables, select.Predicate, [], select.Having, select.Projection, orderings, null, null);
        }

        private static ColumnExpression? ProjectedColumn(SelectExpression select, TableExpression table, IColumn part)
            => select.Projection.Select(item => item.Expression).OfType<ColumnExpression>()
                .FirstOrDefault(item => item.TableAlias == table.Alias && item.Name == part.Name);

        internal static IReadOnlyList<OrderingExpression> CompleteJoinedOrder(
            SelectExpression select, IReadOnlyList<OrderingExpression> orderings)
        {
            // Grouping child counts can change the read order of tied parent
            // rows. Keep every requested sort key before the parent identity.
            if (select is not
                {
                    Alias: null, Limit: null, Offset: null,
                    Tables: [TableExpression { Table: ITable { PrimaryKey: { } key } } table, LeftJoinExpression, ..]
                }
                || select.Tables.Skip(1).Any(item => item is not LeftJoinExpression))
            {
                return orderings;
            }

            List<OrderingExpression> result = [.. orderings];
            foreach (IColumn part in key.Columns)
            {
                if (ProjectedColumn(select, table, part) is not { } column)
                {
                    return orderings;
                }

                if (!orderings.Any(order => order.Expression.Equals(column)))
                {
                    result.Add(new OrderingExpression(column, ascending: true));
                }
            }

            return result;
        }

        private static List<OrderingExpression>? CompleteKeyOrder(SelectExpression select)
        {
            // OpenEdge can return ties in physical record order, which can change after
            // reseeding. Complete a leading primary-key order when reading whole keys.
            // Leave paging and split collection boundaries as EF originally specified.
            if (select is not
                {
                    Alias: null, Tables: [TableExpression { Table: ITable { PrimaryKey: { } key } } table],
                    Orderings.Count: > 0, IsDistinct: false, GroupBy.Count: 0, Offset: null, Limit: null
                })
            {
                return null;
            }

            int prefix = select.Orderings.Count;
            if (prefix == 1 && IsTickOrder(select.Orderings[0].Expression, table, key))
            {
                // Several rows can carry the same clock time or interval. Keep the
                // requested temporal ordering first, then order only those ties.
                prefix = 0;
            }

            if (prefix >= key.Columns.Count)
            {
                return null;
            }

            for (int i = 0; i < prefix; i++)
            {
                if (select.Orderings[i].Expression is not ColumnExpression ordered
                    || ordered.TableAlias != table.Alias || ordered.Name != key.Columns[i].Name)
                {
                    return null;
                }
            }

            List<OrderingExpression> orderings = new List<OrderingExpression>(select.Orderings);
            for (int i = 0; i < key.Columns.Count; i++)
            {
                ColumnExpression? column = ProjectedColumn(select, table, key.Columns[i]);
                if (column == null)
                {
                    return null;
                }

                if (i >= prefix)
                {
                    orderings.Add(new OrderingExpression(column, ascending: true));
                }
            }

            return orderings;
        }

        private static bool IsTickOrder(SqlExpression expression, TableExpression table, IUniqueConstraint key)
        {
            if (expression is SqlUnaryExpression { OperatorType: ExpressionType.Convert } cast
                && (OpenEdgeTimeTicks.IsClock(cast) || OpenEdgeTimeTicks.IsDuration(cast)))
            {
                expression = cast.Operand;
            }

            return expression is ColumnExpression column
                && column.TableAlias == table.Alias
                && (OpenEdgeTimeTicks.IsClock(column) || OpenEdgeTimeTicks.IsDuration(column))
                && !key.Columns.Any(part => part.Name == column.Name);
        }

        private static bool ContainsScalarSubquery(SqlExpression expression)
            => expression switch
            {
                ScalarSubqueryExpression => true,
                SqlUnaryExpression { OperatorType: ExpressionType.Convert or ExpressionType.Negate } unary
                    => ContainsScalarSubquery(unary.Operand),
                SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Add or ExpressionType.Subtract or ExpressionType.Multiply
                        or ExpressionType.Divide or ExpressionType.Modulo
                } binary => ContainsScalarSubquery(binary.Left) || ContainsScalarSubquery(binary.Right),
                SqlFunctionExpression { IsBuiltIn: true, Name: "COALESCE", Arguments: { } arguments }
                    => arguments.Any(ContainsScalarSubquery),
                _ => false
            };

        private static bool HasNamedColumns(SelectExpression select)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ProjectionExpression projection in select.Projection)
            {
                if (projection.Alias.Length == 0 || !names.Add(projection.Alias))
                {
                    return false;
                }
            }

            return select.Projection.Count > 0;
        }

        private static string CreateAlias(IReadOnlyList<ProjectionExpression> projections)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ProjectionExpression projection in projections)
            {
                names.Add(projection.Alias);
                if (projection.Expression is ColumnExpression column)
                {
                    names.Add(column.Name);
                }
            }

            int suffix = projections.Count;
            string alias;
            do
            {
                alias = "oe_order_" + suffix.ToString(CultureInfo.InvariantCulture);
                suffix++;
            }
            while (names.Contains(alias));

            return alias;
        }

        private static int FindPosition(IReadOnlyList<ProjectionExpression> projections, SqlExpression key)
        {
            for (int i = 0; i < projections.Count; i++)
            {
                if (key.Equals(projections[i].Expression))
                {
                    return i + 1;
                }
            }

            return 0;
        }
    }
}
