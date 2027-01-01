#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>Moves a correlation out of a derived table into the immediately enclosing scalar query.</summary>
    internal sealed class OpenEdgeScalarCorrelation(ISqlExpressionFactory sql) : ExpressionVisitor
    {
        private const string CORRELATION_ALIAS = "oe_correlation";
        private SelectExpression? _scope;

        internal static Expression Rewrite(Expression query, ISqlExpressionFactory sql)
        {
            OpenEdgeScalarCorrelation visitor = new OpenEdgeScalarCorrelation(sql);
            return query switch
            {
                ShapedQueryExpression { QueryExpression: SelectExpression select } shaped
                    => shaped.Update(visitor.Visit(select), shaped.ShaperExpression),
                SelectExpression => visitor.Visit(query),
                _ => query
            };
        }

        protected override Expression VisitExtension(Expression node)
        {
            if (node is SelectExpression select)
            {
                SelectExpression? previous = this._scope;
                this._scope = select;
                Expression visited = base.VisitExtension(select);
                this._scope = previous;
                return visited;
            }

            Expression result = base.VisitExtension(node);
            if (result is not ScalarSubqueryExpression scalar || this._scope == null)
            {
                return result;
            }

            SelectExpression subquery = scalar.Subquery;
            IReadOnlyList<TableExpressionBase> tables;
            SqlExpression correlation;
            if (subquery.Tables is [SelectExpression { Alias: { } alias } derived])
            {
                Branch? branch = this.Extract(derived, this._scope, alias, allowExtraColumn: false);
                if (branch == null)
                {
                    return result;
                }

                tables = [branch.Query];
                correlation = branch.Correlation;
            }
            else if (subquery.Tables is [UnionExpression union]
                && union.Source1.Projection.Count == union.Source2.Projection.Count)
            {
                // Both operands must filter on the same enclosing values at the same
                // output positions. New key columns are safe for UNION ALL only.
                Branch? first = this.Extract(union.Source1, this._scope, union.Alias, !union.IsDistinct);
                Branch? second = this.Extract(union.Source2, this._scope, union.Alias, !union.IsDistinct);
                if (first == null || second == null || !first.Positions.SequenceEqual(second.Positions)
                    || !first.Correlation.Equals(second.Correlation))
                {
                    return result;
                }

                if (first.Query.Predicate == null && second.Query.Predicate == null
                    && OpenEdgeSelfUnionCount.CanCollapse(subquery, union))
                {
                    SelectExpression direct = subquery.Update(union.Source1.Tables, union.Source1.Predicate,
                        [], null, subquery.Projection, [], null, null);
                    return scalar.Update(direct);
                }

                tables = [union.Update(first.Query, second.Query)];
                correlation = first.Correlation;
            }
            else if (subquery.Tables is
                [TableExpression source, InnerJoinExpression { Table: SelectExpression { Alias: { } name } joined } join]
                && !HasAlias(this._scope, source.Alias))
            {
                // Moving a joined source's filter into WHERE is valid for an inner
                // join. A left join would lose the null-extended rows.
                Branch? branch = this.Extract(joined, this._scope, name, allowExtraColumn: true);
                if (branch == null)
                {
                    return result;
                }

                tables = [source, join.Update(branch.Query, join.JoinPredicate)];
                correlation = branch.Correlation;
            }
            else
            {
                return result;
            }

            // Keep the equality before the scalar aggregate, ordering and row limit.
            SqlExpression filter = subquery.Predicate == null ? correlation : sql.AndAlso(correlation, subquery.Predicate);
            SelectExpression updated = subquery.Update(tables, filter, subquery.GroupBy, subquery.Having,
                subquery.Projection, subquery.Orderings, subquery.Offset, subquery.Limit);
            return scalar.Update(updated);
        }

        private Branch? Extract(SelectExpression branch, SelectExpression parent, string alias, bool allowExtraColumn)
        {
            if (branch.Tables is not [TableExpression table] || branch.Predicate == null
                || branch.GroupBy.Count != 0 || branch.Having != null || branch.Orderings.Count != 0
                || branch.Limit != null || branch.Offset != null)
            {
                return null;
            }

            List<ProjectionExpression> projections = [.. branch.Projection];
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ProjectionExpression item in projections)
            {
                if (!names.Add(item.Alias) || item.Expression is not SqlConstantExpression
                    && (item.Expression is not ColumnExpression column || column.TableAlias != table.Alias))
                {
                    return null;
                }
            }

            List<int> positions = new List<int>();
            SqlExpression? correlation = null;
            SqlExpression? local = null;
            foreach (SqlExpression term in Conjuncts(branch.Predicate))
            {
                if (IsLocal(term, table.Alias))
                {
                    local = local == null ? term : sql.AndAlso(local, term);
                    continue;
                }

                if (term is not SqlBinaryExpression
                    {
                        OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
                    } key)
                {
                    return null;
                }

                (ColumnExpression inner, ColumnExpression outer) = left.TableAlias == table.Alias ? (left, right) : (right, left);
                if (inner.TableAlias != table.Alias || inner.Type == typeof(bool)
                    || string.Equals(outer.TableAlias, table.Alias, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(outer.TableAlias, alias, StringComparison.OrdinalIgnoreCase)
                    || !HasAlias(parent, outer.TableAlias))
                {
                    return null;
                }

                int position = projections.FindIndex(item => item.Expression is ColumnExpression c && c.Name == inner.Name);
                if (position < 0)
                {
                    string added = positions.Count == 0 ? CORRELATION_ALIAS : $"{CORRELATION_ALIAS}_{positions.Count}";
                    if (!allowExtraColumn || branch.IsDistinct || !names.Add(added))
                    {
                        return null;
                    }

                    position = projections.Count;
                    projections.Add(new ProjectionExpression(inner, added));
                }

                string name = projections[position].Alias;
                if (name.Length == 0)
                {
                    return null;
                }

                positions.Add(position);
                ColumnExpression projected = new ColumnExpression(name, alias, inner.Type, inner.TypeMapping, inner.IsNullable);
                SqlBinaryExpression lifted = left == inner ? key.Update(projected, outer) : key.Update(outer, projected);
                correlation = correlation == null ? lifted : sql.AndAlso(correlation, lifted);
            }

            if (correlation == null)
            {
                return null;
            }

            SelectExpression query = branch.Update(branch.Tables, local, [], null, projections, [], null, null);
            return new Branch(query, correlation, positions);
        }

        private static bool HasAlias(SelectExpression select, string alias)
            => select.Tables.Any(source => (source is JoinExpressionBase join ? join.Table : source).Alias == alias);

        private static IEnumerable<SqlExpression> Conjuncts(SqlExpression predicate)
        {
            if (predicate is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } conjunction)
            {
                return Conjuncts(conjunction.Left).Concat(Conjuncts(conjunction.Right));
            }

            return [predicate];
        }

        private static bool IsLocal(SqlExpression? expression, string alias)
            => expression switch
            {
                null or SqlConstantExpression or SqlParameterExpression => true,
                ColumnExpression column => column.TableAlias == alias,
                SqlUnaryExpression unary => IsLocal(unary.Operand, alias),
                SqlBinaryExpression binary => IsLocal(binary.Left, alias) && IsLocal(binary.Right, alias),
                LikeExpression like => IsLocal(like.Match, alias) && IsLocal(like.Pattern, alias) && IsLocal(like.EscapeChar, alias),
                _ => false
            };

        private sealed record Branch(SelectExpression Query, SqlExpression Correlation, IReadOnlyList<int> Positions);
    }
}
