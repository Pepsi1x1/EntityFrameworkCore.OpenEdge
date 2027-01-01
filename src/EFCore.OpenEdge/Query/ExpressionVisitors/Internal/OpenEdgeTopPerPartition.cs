#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>Collapses duplicates when every row in a first-per-key projection has the same visible values.</summary>
    internal sealed class OpenEdgeTopPerPartition(ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings) : ExpressionVisitor
    {
        internal static Expression Rewrite(Expression query, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
        {
            OpenEdgeTopPerPartition visitor = new OpenEdgeTopPerPartition(sql, mappings);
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
            Expression visited = base.VisitExtension(node);
            if (visited is SelectExpression { GroupBy.Count: > 0 } grouped)
            {
                SelectExpression sourceGroup = OpenEdgeGroupedLookup.Rewrite(grouped);
                return OpenEdgeGroupRepresentative.Rewrite(sourceGroup, sql, mappings);
            }

            if (visited is not SelectExpression
                {
                    Tables: [SelectExpression source],
                    Predicate: SqlBinaryExpression
                    {
                        OperatorType: ExpressionType.LessThanOrEqual or ExpressionType.Equal,
                        Left: ColumnExpression ordinal, Right: SqlConstantExpression { Value: 1 or 1L }
                    }
                } result
                || source.Alias != ordinal.TableAlias || source.Tables.Count < 2
                || source.IsDistinct || source.GroupBy.Count != 0 || source.Having != null
                || source.Orderings.Count != 0 || source.Offset != null || source.Limit != null)
            {
                return visited;
            }

            for (int i = 0; i < source.Projection.Count; i++)
            {
                ProjectionExpression item = source.Projection[i];
                if (item.Alias != ordinal.Name || item.Expression is not RowNumberExpression row
                    || !HasOneValuePerPartition(source, row, i))
                {
                    continue;
                }

                // The original joins and filters still determine which partitions exist.
                // DISTINCT keeps exactly one row for each complete projected key. Replace
                // only the window value, preserving the shape and the outer row filter.
                ProjectionExpression[] projections = [.. source.Projection];
                SqlExpression one = sql.Constant(1L);
                projections[i] = item.Update(sql.ApplyDefaultTypeMapping(one));
                SelectExpression collapsed = source.Update(source.Tables, source.Predicate, [], null, projections, [], null, null);
                collapsed.IsDistinct = true;
                return result.Update([collapsed], result.Predicate, result.GroupBy, result.Having,
                    result.Projection, result.Orderings, result.Offset, result.Limit);
            }

            return visited;
        }

        private static bool HasOneValuePerPartition(SelectExpression source, RowNumberExpression row, int rowIndex)
        {
            if (row.Partitions is not [ColumnExpression first, ..])
            {
                return false;
            }

            string owner = first.TableAlias;
            HashSet<string> partition = new HashSet<string>();
            foreach (SqlExpression part in row.Partitions)
            {
                if (part is not ColumnExpression column || column.TableAlias != owner)
                {
                    return false;
                }

                partition.Add(column.Name);
            }

            foreach (OrderingExpression ordering in row.Orderings)
            {
                if (ordering.Expression is not ColumnExpression column
                    || column.TableAlias != owner || !partition.Contains(column.Name))
                {
                    return false;
                }
            }

            HashSet<string> determined = new HashSet<string>();
            foreach (TableExpressionBase sourceTable in source.Tables)
            {
                TableExpressionBase table = sourceTable is JoinExpressionBase join ? join.Table : sourceTable;
                if (sourceTable is not (TableExpression or InnerJoinExpression or LeftJoinExpression or CrossJoinExpression)
                    || table is not TableExpression { Table: ITable { PrimaryKey: { } key } } keyed)
                {
                    return false;
                }

                if (keyed.Alias == owner)
                {
                    if (sourceTable is LeftJoinExpression || !key.Columns.All(column => partition.Contains(column.Name)))
                    {
                        return false;
                    }

                    determined.Add(owner);
                }
                else if (sourceTable is PredicateJoinExpressionBase link)
                {
                    // A nullable reference is still determined when every part of its
                    // key is matched against already determined columns and nothing else.
                    HashSet<string> matched = new HashSet<string>();
                    if (CollectMatches(link.JoinPredicate, keyed.Alias, determined, matched)
                        && key.Columns.All(column => matched.Contains(column.Name)))
                    {
                        determined.Add(keyed.Alias);
                    }
                }
            }

            if (!determined.Contains(owner) || determined.Count == source.Tables.Count)
            {
                return false;
            }

            for (int i = 0; i < source.Projection.Count; i++)
            {
                if (i == rowIndex)
                {
                    continue;
                }

                if (source.Projection[i].Expression is not ColumnExpression column || !determined.Contains(column.TableAlias))
                {
                    return false;
                }

                if (column.TableAlias == owner)
                {
                    partition.Remove(column.Name);
                }
            }

            // Otherwise two different partitions with identical payloads could merge.
            return partition.Count == 0;
        }

        private static bool CollectMatches(SqlExpression predicate, string target,
            HashSet<string> determined, HashSet<string> matched)
        {
            if (predicate is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } conjunction)
            {
                return CollectMatches(conjunction.Left, target, determined, matched)
                    && CollectMatches(conjunction.Right, target, determined, matched);
            }

            if (predicate is not SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
                } || left.Type != right.Type || left.TypeMapping?.StoreTypeNameBase != right.TypeMapping?.StoreTypeNameBase)
            {
                return false;
            }

            (ColumnExpression key, ColumnExpression value) = left.TableAlias == target ? (left, right) : (right, left);
            if (key.TableAlias != target || !determined.Contains(value.TableAlias))
            {
                return false;
            }

            matched.Add(key.Name);
            return true;
        }
    }
}
