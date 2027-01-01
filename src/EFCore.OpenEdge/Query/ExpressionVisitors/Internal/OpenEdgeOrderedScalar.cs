#nullable enable

using System.Collections.Generic;
using System.Globalization;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Query.Sql.Internal;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>Resolves first-child sort keys without a nested correlated FETCH inside a derived page.</summary>
    internal static class OpenEdgeOrderedScalar
    {
        internal static SqlExpression RewriteJoin(SqlExpression predicate, ISqlExpressionFactory sql)
        {
            if (predicate is not SqlBinaryExpression binary)
            {
                return predicate;
            }

            if (binary.OperatorType == ExpressionType.AndAlso)
            {
                return binary.Update(RewriteJoin(binary.Left, sql), RewriteJoin(binary.Right, sql));
            }

            return binary.OperatorType == ExpressionType.Equal
                ? binary.Update(FirstKey(binary.Left, sql), FirstKey(binary.Right, sql))
                : predicate;
        }

        internal static SqlExpression FirstKey(SqlExpression operand, ISqlExpressionFactory sql)
        {
            // OpenEdge rejects a correlated FETCH in ON. When the result is the
            // leading sort key itself the extremum is equivalent, including ties
            // and the NULL returned by a scalar subquery with no rows. MIN ignores
            // NULL, so nullable keys must keep their original ordering.
            if (operand is not ScalarSubqueryExpression scalar
                || scalar.Subquery is not
                {
                    Projection: [ProjectionExpression { Expression: ColumnExpression { IsNullable: false } key } projection],
                    Orderings: [OrderingExpression first, ..],
                    Limit: SqlConstantExpression { Value: 1 }, Offset: null, GroupBy.Count: 0,
                    IsDistinct: false, Having: null
                } query
                || !key.Equals(first.Expression)
                || key.Type != typeof(int) && key.Type != typeof(long) && key.Type != typeof(short))
            {
                return operand;
            }

            string function = first.IsAscending ? "MIN" : "MAX";
            SqlExpression value = sql.Function(function, [key], true, [false], key.Type, key.TypeMapping);
            SelectExpression aggregate = query.Update(
                query.Tables, query.Predicate, [], null, [projection.Update(value)], [], null, null);
            return scalar.Update(aggregate);
        }

        internal static SelectExpression Rewrite(
            SelectExpression select, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
        {
            if (select.Alias == null)
            {
                return OpenEdgeScalarEquality.Rewrite(select, sql);
            }

            if (select.Tables is not [TableExpression parent]
                || select.IsDistinct || select.GroupBy.Count != 0 || select.Having != null
                || select is { Offset: null, Limit: null })
            {
                return select;
            }

            // OpenEdgeOrdering has already resolved computed sort keys to one-based
            // projection positions. Keep those positions and their aliases unchanged.
            ProjectionExpression[]? projections = null;
            foreach (OrderingExpression ordering in select.Orderings)
            {
                if (ordering.Expression is not SqlFragmentExpression ordinal
                    || !int.TryParse(ordinal.Sql, NumberStyles.None, CultureInfo.InvariantCulture, out int position)
                    || position < 1 || position > select.Projection.Count)
                {
                    continue;
                }

                ProjectionExpression projection = select.Projection[position - 1];
                if (projection.Expression is ScalarSubqueryExpression scalar
                    && scalar.Subquery.Offset == null
                    && RankAt(scalar, parent.Alias, null, sql, mappings) is { } ranked)
                {
                    projections ??= [.. select.Projection];
                    projections[position - 1] = projection.Update(ranked);
                }
            }

            return projections == null
                ? select
                : select.Update(select.Tables, select.Predicate, select.GroupBy, select.Having,
                    projections, select.Orderings, select.Offset, select.Limit);
        }

        internal static ScalarSubqueryExpression RewriteIndex(
            ScalarSubqueryExpression scalar, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
        {
            SelectExpression child = scalar.Subquery;
            if (child.Offset is ColumnExpression index && index.Type == typeof(int))
            {
                return RankAt(scalar, index.TableAlias, index, sql, mappings) ?? scalar;
            }

            if (!IsUnorderedFirstChild(child)
                || child.Tables is not [TableExpression { Table: ITable { PrimaryKey: { } key } } table])
            {
                return scalar;
            }

            // OpenEdge can scan an FK index in either physical record order.
            // Keep independently projected values from the same first child
            // by using its complete primary key when no order was specified.
            List<OrderingExpression> order = new List<OrderingExpression>();
            foreach (IColumn column in key.Columns)
            {
                ColumnExpression part = new ColumnExpression(column.Name, table.Alias, column, column.ProviderClrType,
                    column.StoreTypeMapping, nullable: false);
                order.Add(new OrderingExpression(part, ascending: true));
            }

            return scalar.Update(child.Update(child.Tables, child.Predicate, [], null,
                child.Projection, order, null, child.Limit));
        }

        internal static bool IsUnorderedFirstChild(SelectExpression child)
            => child is
            {
                Alias: null, Tables: [TableExpression table], Orderings.Count: 0, GroupBy.Count: 0,
                IsDistinct: false, Having: null, Offset: null, Limit: SqlConstantExpression { Value: 1 },
                Projection: [{ Expression: ColumnExpression value }],
                Predicate: SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal, Left: ColumnExpression first, Right: ColumnExpression second
                }
            }
            && value.TableAlias == table.Alias
            && (first.TableAlias == table.Alias) != (second.TableAlias == table.Alias);

        private static ScalarSubqueryExpression? RankAt(ScalarSubqueryExpression scalar, string parent,
            ColumnExpression? index, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
        {
            SelectExpression child = scalar.Subquery;
            if (child.Alias != null || child.Tables is not [{ Alias: { } alias }] || alias == parent
                || child.Projection is not [{ Expression: ColumnExpression value }] || value.TableAlias != alias
                || child.IsDistinct || child.GroupBy.Count != 0 || child.Having != null || child.Predicate == null
                || child.Limit is not SqlConstantExpression { Value: 1 } || child.Orderings.Count == 0)
            {
                return null;
            }

            List<SqlExpression> partitions = new List<SqlExpression>();
            SqlExpression? filter = null;
            if (!Split(child.Predicate, parent, alias, partitions, ref filter, sql) || partitions.Count == 0)
            {
                return null;
            }

            // Preserve the outer correlation in the scalar query. Only the local
            // filters belong in the count of preceding rows in this partition.
            SelectExpression candidates = child.Update(child.Tables, filter, [], null, child.Projection, [], null, null);
            RelationalTypeMapping number = mappings.GetMapping(typeof(long));
            RowNumberExpression row = new RowNumberExpression(partitions, child.Orderings, number);
            if (Position(candidates, row, sql, mappings) is not { } position)
            {
                return null;
            }

            SqlExpression one = sql.Constant(1L, number);
            // OFFSET is zero-based. Widen before incrementing so an Int32.MaxValue
            // index yields an empty scalar rather than overflowing in the database.
            SqlExpression target = one;
            if (index != null)
            {
                SqlExpression offset = sql.Convert(index, typeof(long), number);
                target = sql.Add(offset, one, number);
            }

            SqlExpression atIndex = sql.Equal(position, target);
            SqlExpression predicate = sql.AndAlso(child.Predicate, atIndex);
            SelectExpression result = child.Update(child.Tables, predicate, [], null, child.Projection, [], null, null);
            return scalar.Update(result);
        }

        internal static ScalarSubqueryExpression? Position(SelectExpression candidates, RowNumberExpression row,
            ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
        {
            RelationalTypeMapping boolean = mappings.GetMapping(typeof(bool));
            OpenEdgeRowNumberPredicate rank = new OpenEdgeRowNumberPredicate(boolean);
            if (rank.Create(candidates, row) is not { } throughCurrent)
            {
                return null;
            }

            SqlExpression star = sql.Fragment("*");
            SqlExpression count = sql.Function("COUNT", [star], false, [false], typeof(long), row.TypeMapping);
            ProjectionExpression total = new ProjectionExpression(count, string.Empty);
            SelectExpression ranked = candidates.Update(rank.Tables, throughCurrent, [], null, [total], [], null, null);
            return new ScalarSubqueryExpression(ranked);
        }

        private static bool Split(SqlExpression predicate, string parent, string child,
            List<SqlExpression> partitions, ref SqlExpression? filter, ISqlExpressionFactory sql)
        {
            if (predicate is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } conjunction)
            {
                return Split(conjunction.Left, parent, child, partitions, ref filter, sql)
                    && Split(conjunction.Right, parent, child, partitions, ref filter, sql);
            }

            if (predicate is SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
                } && (left.TableAlias == parent && right.TableAlias == child
                    || right.TableAlias == parent && left.TableAlias == child))
            {
                partitions.Add(left.TableAlias == child ? left : right);
                return true;
            }

            if (!IsLocal(predicate, child))
            {
                return false;
            }

            filter = filter == null ? predicate : sql.AndAlso(filter, predicate);
            return true;
        }

        private static bool IsLocal(SqlExpression expression, string child)
            => expression switch
            {
                SqlConstantExpression or SqlParameterExpression => true,
                ColumnExpression column => column.TableAlias == child,
                SqlBinaryExpression binary => IsLocal(binary.Left, child) && IsLocal(binary.Right, child),
                SqlUnaryExpression unary => IsLocal(unary.Operand, child),
                _ => false
            };
    }
}
