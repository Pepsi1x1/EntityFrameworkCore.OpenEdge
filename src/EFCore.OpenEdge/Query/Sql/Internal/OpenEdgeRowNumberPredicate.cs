#nullable enable

using System.Collections.Generic;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.Sql.Internal
{
    /// <summary>Builds a correlated count of rows up to and including the current row in a partition.</summary>
    internal sealed class OpenEdgeRowNumberPredicate(RelationalTypeMapping booleanMapping) : ExpressionVisitor
    {
        private readonly Dictionary<string, string> _aliases = new Dictionary<string, string>();
        private readonly List<TableExpressionBase> _tables = new List<TableExpressionBase>();
        private readonly HashSet<string> _optional = new HashSet<string>();
        private string? _subqueryAlias;
        private bool _supported = true;

        internal IReadOnlyList<TableExpressionBase> Tables => this._tables;

        internal SqlExpression? Create(SelectExpression select, RowNumberExpression row)
        {
            List<ColumnExpression> keys = new List<ColumnExpression>();
            foreach (TableExpressionBase source in select.Tables)
            {
                if (!this.AddSource(source, keys))
                {
                    return null;
                }
            }

            List<OrderingExpression> orderings = new List<OrderingExpression>();
            List<ColumnExpression> partitions = new List<ColumnExpression>();
            HashSet<(string Alias, string Name)> identified = new HashSet<(string, string)>();
            foreach (SqlExpression partition in row.Partitions)
            {
                ColumnExpression? column = this.RankColumn(partition, select.Predicate);
                if (column == null)
                {
                    return null;
                }

                partitions.Add(column);
                identified.Add((column.TableAlias, column.Name));
            }

            // A partition containing every source key has a single row. EF can
            // request a composite sort expression which cannot affect its rank.
            bool singleton = keys.TrueForAll(key => identified.Contains((key.TableAlias, key.Name)));
            foreach (OrderingExpression ordering in row.Orderings)
            {
                ColumnExpression? column = this.RankColumn(ordering.Expression, select.Predicate);
                if (column != null)
                {
                    orderings.Add(ordering.Update(column));
                    identified.Add((column.TableAlias, column.Name));
                }
                else if (!singleton && ordering.Expression is not SqlFragmentExpression { Sql: "(SELECT 1)" })
                {
                    return null;
                }
            }

            // An inner equijoin identifies the matching foreign key whenever its other side
            // already participates in the ranking. A left join has no such guarantee.
            foreach (TableExpressionBase table in select.Tables)
            {
                if (table is InnerJoinExpression join)
                {
                    IncludeEqualColumns(join.JoinPredicate, identified);
                }
            }

            // Each source that can multiply rows contributes a key. Their combination
            // identifies one row even when several rows share the requested sort values.
            foreach (ColumnExpression key in keys)
            {
                if (!identified.Contains((key.TableAlias, key.Name)))
                {
                    orderings.Add(new OrderingExpression(key, ascending: true));
                }
            }

            if (orderings.Count == 0)
            {
                orderings.Add(new OrderingExpression(keys[0], ascending: true));
            }

            SqlExpression predicate = this.ThroughCurrentRow(orderings);
            foreach (ColumnExpression column in partitions)
            {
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

        private bool AddSource(TableExpressionBase source, List<ColumnExpression> keys)
        {
            TableExpressionBase? table = source switch
            {
                TableExpression or SelectExpression or UnionExpression => source,
                InnerJoinExpression inner => inner.Table,
                LeftJoinExpression left => left.Table,
                CrossJoinExpression cross => cross.Table,
                _ => null
            };
            if (table?.Alias is not { } alias)
            {
                return false;
            }

            bool optional = source is LeftJoinExpression;
            // Referencing a missing outer-joined row from a correlated COUNT can make
            // OpenEdge return NULL. A to-one join never needs its own tie-breaker.
            if (!optional || !OpenEdgeRankKey.HasAtMostOneMatch(source))
            {
                if (table is TableExpression { Table: ITable { PrimaryKey: { } key } })
                {
                    foreach (IColumn column in key.Columns)
                    {
                        keys.Add(new ColumnExpression(
                            column.Name, alias, column, column.ProviderClrType, column.StoreTypeMapping, optional));
                    }
                }
                else if (!OpenEdgeRankKey.TryProject(table, keys, optional))
                {
                    return false;
                }
            }

            this._aliases.Add(alias, "oe_rank_" + alias);
            if (optional)
            {
                this._optional.Add(alias);
            }

            // Visit both the joined table and its ON predicate in the candidate scope.
            this._tables.Add((TableExpressionBase)this.Visit(source));
            return this._supported;
        }

        private static void IncludeEqualColumns(SqlExpression predicate, HashSet<(string Alias, string Name)> identified)
        {
            if (predicate is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } conjunction)
            {
                IncludeEqualColumns(conjunction.Left, identified);
                IncludeEqualColumns(conjunction.Right, identified);
            }
            else if (predicate is SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
                })
            {
                if (identified.Contains((left.TableAlias, left.Name)))
                {
                    identified.Add((right.TableAlias, right.Name));
                }
                else if (identified.Contains((right.TableAlias, right.Name)))
                {
                    identified.Add((left.TableAlias, left.Name));
                }
            }
        }

        protected override Expression VisitExtension(Expression node)
        {
            if (node is TableExpressionBase { Alias: { } alias } table)
            {
                if (alias == this._subqueryAlias)
                {
                    return table;
                }

                if (this._aliases.TryGetValue(alias, out string? replacement))
                {
                    // Derived tables have an independent scope; change only their exposed alias.
                    return table.WithAlias(replacement);
                }
            }

            if (node is ColumnExpression column)
            {
                if (column.TableAlias == this._subqueryAlias)
                {
                    return column;
                }

                if (this._aliases.ContainsKey(column.TableAlias))
                {
                    return this.Rebind(column);
                }
            }

            // A filtered include may count rows correlated to the candidate.
            // Preserve the inner table and rewrite only its references to outer rows.
            if (node is SelectExpression { Alias: null, Tables: [TableExpression inner] }
                && this._subqueryAlias == null && !this._aliases.ContainsValue(inner.Alias))
            {
                this._subqueryAlias = inner.Alias;
                Expression subquery = base.VisitExtension(node);
                this._subqueryAlias = null;
                return subquery;
            }

            // A nested query or external reference needs its own scope and alias handling.
            if (node is ColumnExpression or SelectExpression or RowNumberExpression)
            {
                this._supported = false;
                return node;
            }

            return base.VisitExtension(node);
        }

        private ColumnExpression? RankColumn(SqlExpression expression, SqlExpression? predicate)
        {
            // EF guards optional dependents in shared tables with CASE WHEN presence checks.
            // A filtered source can already require those checks for every row in this window.
            if (predicate != null && expression is CaseExpression
                {
                    Operand: null,
                    WhenClauses: [CaseWhenClause clause],
                    ElseResult: null or SqlConstantExpression { Value: null }
                } && RequiresPresence(predicate, clause.Test))
            {
                expression = clause.Result;
            }

            if (expression is not ColumnExpression column || !this._aliases.ContainsKey(column.TableAlias))
            {
                return null;
            }

            return this._optional.Contains(column.TableAlias) ? column.MakeNullable() : column;
        }

        private static bool RequiresPresence(SqlExpression predicate, SqlExpression guard)
        {
            if (guard is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } checks)
            {
                return RequiresPresence(predicate, checks.Left) && RequiresPresence(predicate, checks.Right);
            }

            if (predicate is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } filters)
            {
                return RequiresPresence(filters.Left, guard) || RequiresPresence(filters.Right, guard);
            }

            // Matching an IS NOT NULL inside an OR would admit rows where the guard is false.
            return guard is SqlUnaryExpression { OperatorType: ExpressionType.NotEqual, Operand: ColumnExpression }
                && guard.Equals(predicate);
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
                    // LINQ places nulls first ascending and last descending. Equal
                    // nulls still compare the remaining keys, including the tie-breaker.
                    SqlExpression nullFirst = this.NullTest(ascending ? other : current, isNull: true);
                    SqlExpression nonNullLast = this.NullTest(ascending ? current : other, isNull: false);
                    SqlExpression nulls = this.Binary(ExpressionType.AndAlso, nullFirst, nonNullLast);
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
            => new ColumnExpression(column.Name, this._aliases[column.TableAlias], column.Column,
                column.Type, column.TypeMapping, column.IsNullable);

        private SqlBinaryExpression Binary(ExpressionType operation, SqlExpression left, SqlExpression right)
            => new SqlBinaryExpression(operation, left, right, typeof(bool), booleanMapping);

        private SqlUnaryExpression NullTest(SqlExpression operand, bool isNull)
            => new SqlUnaryExpression(isNull ? ExpressionType.Equal : ExpressionType.NotEqual, operand, typeof(bool), booleanMapping);
    }
}
