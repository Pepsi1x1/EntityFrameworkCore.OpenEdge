#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.Sql.Internal
{
    /// <summary>Builds a correlated count of rows up to and including the current row in a partition.</summary>
    internal sealed class OpenEdgeRowNumberPredicate(
        TableExpression source,
        TableExpression candidate,
        RelationalTypeMapping booleanMapping) : ExpressionVisitor
    {
        private bool _supported = true;

        internal SqlExpression? Create(SelectExpression select, RowNumberExpression row, IUniqueConstraint key)
        {
            List<OrderingExpression> orderings = new List<OrderingExpression>();
            foreach (OrderingExpression ordering in row.Orderings)
            {
                if (ordering.Expression is ColumnExpression column && column.TableAlias == source.Alias)
                {
                    orderings.Add(ordering);
                }
                else if (ordering.Expression is not SqlFragmentExpression { Sql: "(SELECT 1)" })
                {
                    return null;
                }
            }

            // Equal sort values must not receive the same ordinal. A complete key
            // also gives a stable order when EF supplies its constant fallback.
            foreach (IColumn column in key.Columns)
            {
                if (!orderings.Any(ordering => ordering.Expression is ColumnExpression item && item.Name == column.Name))
                {
                    ColumnExpression tieBreaker = new ColumnExpression(
                        column.Name, source.Alias, column, column.ProviderClrType, column.StoreTypeMapping, nullable: false);
                    orderings.Add(new OrderingExpression(tieBreaker, ascending: true));
                }
            }

            SqlExpression predicate = this.ThroughCurrentRow(orderings);
            foreach (SqlExpression partition in row.Partitions)
            {
                if (partition is not ColumnExpression column || column.TableAlias != source.Alias)
                {
                    return null;
                }

                ColumnExpression other = this.Rebind(column);
                SqlExpression match = this.EqualIncludingNulls(other, column);
                predicate = this.Binary(ExpressionType.AndAlso, match, predicate);
            }

            if (select.Predicate != null)
            {
                SqlExpression filtered = (SqlExpression)this.Visit(select.Predicate);
                predicate = this.Binary(ExpressionType.AndAlso, filtered, predicate);
            }

            return this._supported ? predicate : null;
        }

        protected override Expression VisitExtension(Expression node)
        {
            // A nested query or external reference needs its own scope and alias handling.
            if (node is ColumnExpression column && column.TableAlias == source.Alias)
            {
                return this.Rebind(column);
            }

            if (node is ColumnExpression or SelectExpression or RowNumberExpression)
            {
                this._supported = false;
                return node;
            }

            return base.VisitExtension(node);
        }

        private SqlExpression ThroughCurrentRow(IReadOnlyList<OrderingExpression> orderings)
        {
            SqlExpression? suffix = null;
            for (int index = orderings.Count - 1; index >= 0; index--)
            {
                OrderingExpression ordering = orderings[index];
                ColumnExpression current = (ColumnExpression)ordering.Expression;
                ColumnExpression other = this.Rebind(current);
                bool ascending = ordering.IsAscending;
                ExpressionType comparison = ascending ? ExpressionType.LessThan : ExpressionType.GreaterThan;
                SqlExpression earlier = this.Binary(comparison, other, current);

                if (current.IsNullable)
                {
                    // OpenEdge places NULL after all non-null values in ascending order.
                    SqlExpression nullLast = this.NullTest(ascending ? current : other, isNull: true);
                    SqlExpression nonNullFirst = this.NullTest(ascending ? other : current, isNull: false);
                    SqlExpression nulls = this.Binary(ExpressionType.AndAlso, nullLast, nonNullFirst);
                    earlier = this.Binary(ExpressionType.OrElse, earlier, nulls);
                }
                else if (suffix == null)
                {
                    comparison = ascending ? ExpressionType.LessThanOrEqual : ExpressionType.GreaterThanOrEqual;
                    suffix = this.Binary(comparison, other, current);
                    continue;
                }

                SqlExpression equal = this.EqualIncludingNulls(other, current);
                SqlExpression ties = suffix == null ? equal : this.Binary(ExpressionType.AndAlso, equal, suffix);
                suffix = this.Binary(ExpressionType.OrElse, earlier, ties);
            }

            return suffix ?? throw new System.InvalidOperationException("A row ordering requires a key column.");
        }

        private SqlExpression EqualIncludingNulls(ColumnExpression other, ColumnExpression current)
        {
            SqlExpression equal = this.Binary(ExpressionType.Equal, other, current);
            if (!current.IsNullable)
            {
                return equal;
            }

            SqlExpression left = this.NullTest(other, isNull: true);
            SqlExpression right = this.NullTest(current, isNull: true);
            SqlExpression bothNull = this.Binary(ExpressionType.AndAlso, left, right);
            return this.Binary(ExpressionType.OrElse, equal, bothNull);
        }

        private ColumnExpression Rebind(ColumnExpression column)
            => new ColumnExpression(column.Name, candidate.Alias, column.Column, column.Type, column.TypeMapping, column.IsNullable);

        private SqlBinaryExpression Binary(ExpressionType operation, SqlExpression left, SqlExpression right)
            => new SqlBinaryExpression(operation, left, right, typeof(bool), booleanMapping);

        private SqlUnaryExpression NullTest(SqlExpression operand, bool isNull)
            => new SqlUnaryExpression(isNull ? ExpressionType.Equal : ExpressionType.NotEqual, operand, typeof(bool), booleanMapping);
    }
}
