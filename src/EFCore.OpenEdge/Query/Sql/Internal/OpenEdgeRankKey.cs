#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.Sql.Internal
{
    /// <summary>Finds a projected row identity for derived sources used by partitioned paging.</summary>
    internal static class OpenEdgeRankKey
    {
        internal static bool TryProject(TableExpressionBase source, List<ColumnExpression> keys, bool optional)
        {
            if (source.Alias == null)
            {
                return false;
            }

            if (source is SelectExpression { GroupBy.Count: > 0 } grouped)
            {
                // GROUP BY gives one row per complete tuple, including a null group.
                // Missing any component would let separate groups collapse into a tie.
                foreach (SqlExpression term in grouped.GroupBy)
                {
                    if (term is not ColumnExpression column)
                    {
                        return false;
                    }

                    int ordinal = FindColumn(grouped, column.TableAlias, column.Name);
                    if (ordinal < 0)
                    {
                        return false;
                    }

                    AddKey(grouped.Projection[ordinal], source.Alias, keys, optional || column.IsNullable);
                }

                return true;
            }

            if (source is SelectExpression { Tables: [TableExpressionBase first, ..], GroupBy.Count: 0, Having: null, IsDistinct: false } select
                && first.Alias != null && select.Tables.Skip(1).All(HasAtMostOneMatch))
            {
                if (first is TableExpression { Table: ITable { PrimaryKey: { } key } })
                {
                    return Project(select, first.Alias, key.Columns.Select(column => column.Name), keys, optional);
                }

                // EF keeps a select over the TPC union even when SQL generation can
                // omit that layer. Trace projected keys through both sets of aliases.
                List<ColumnExpression> inner = new List<ColumnExpression>();
                if (first is UnionExpression && TryProject(first, inner, optional))
                {
                    return Project(select, first.Alias, inner.Select(column => column.Name), keys, optional);
                }

                return false;
            }

            if (source is not UnionExpression
                {
                    IsDistinct: false,
                    Source1: { Tables: [TableExpression { Table: ITable { PrimaryKey: { } leftKey } } left], GroupBy.Count: 0 } leftQuery,
                    Source2: { Tables: [TableExpression { Table: ITable { PrimaryKey: { } rightKey } } right], GroupBy.Count: 0 } rightQuery
                }
                || ReferenceEquals(left.Table, right.Table)
                || leftKey.Columns.Count != rightKey.Columns.Count
                || !leftKey.MappedKeys.Any(mapped => mapped.DeclaringEntityType.GetMappingStrategy() == RelationalAnnotationNames.TpcMappingStrategy
                    && rightKey.MappedKeys.Contains(mapped)))
            {
                return false;
            }

            // TPC guarantees a common key across concrete types. An arbitrary UNION ALL
            // can contain duplicate keys, even if each input has its own primary key.
            for (int i = 0; i < leftKey.Columns.Count; i++)
            {
                int ordinal = FindColumn(leftQuery, left.Alias, leftKey.Columns[i].Name);
                if (ordinal < 0 || FindColumn(rightQuery, right.Alias, rightKey.Columns[i].Name) != ordinal)
                {
                    return false;
                }

                AddKey(leftQuery.Projection[ordinal], source.Alias, keys, optional);
            }

            return true;
        }

        private static bool Project(
            SelectExpression select, string alias, IEnumerable<string> names, List<ColumnExpression> keys, bool optional)
        {
            foreach (string name in names)
            {
                int ordinal = FindColumn(select, alias, name);
                if (ordinal < 0)
                {
                    return false;
                }

                AddKey(select.Projection[ordinal], select.Alias!, keys, optional);
            }

            return true;
        }

        private static void AddKey(ProjectionExpression projection, string alias, List<ColumnExpression> keys, bool optional)
        {
            ColumnExpression column = (ColumnExpression)projection.Expression;
            keys.Add(new ColumnExpression(projection.Alias, alias, column.Column, column.Type, column.TypeMapping, optional));
        }

        private static int FindColumn(SelectExpression source, string alias, string name)
        {
            for (int i = 0; i < source.Projection.Count; i++)
            {
                if (source.Projection[i].Expression is ColumnExpression column && column.TableAlias == alias && column.Name == name)
                {
                    return i;
                }
            }

            return -1;
        }

        internal static bool HasAtMostOneMatch(TableExpressionBase table)
        {
            if (table is not PredicateJoinExpressionBase { Table.Alias: { } alias } join
                || join is not (InnerJoinExpression or LeftJoinExpression))
            {
                return false;
            }

            TableExpression? source = join.Table switch
            {
                TableExpression direct => direct,
                SelectExpression { Tables: [TableExpression inner], GroupBy.Count: 0 } => inner,
                _ => null
            };
            if (source?.Table is not ITable metadata)
            {
                return false;
            }

            // A simple equality on every unique column limits a join to one row.
            // A filtered index only guarantees uniqueness for a subset of the table.
            return metadata.UniqueConstraints.Any(key => key.Columns.All(IsBound))
                || metadata.Indexes.Any(index => index.IsUnique && index.Filter == null && index.Columns.All(IsBound));

            bool IsBound(IColumn column)
            {
                string name = column.Name;
                if (join.Table is SelectExpression projection)
                {
                    int ordinal = FindColumn(projection, source.Alias, name);
                    if (ordinal < 0)
                    {
                        return false;
                    }

                    name = projection.Projection[ordinal].Alias;
                }

                return IsConstrained(join.JoinPredicate, alias, name);
            }
        }

        private static bool IsConstrained(SqlExpression predicate, string alias, string name)
        {
            if (predicate is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } and)
            {
                return IsConstrained(and.Left, alias, name) || IsConstrained(and.Right, alias, name);
            }

            return predicate is SqlBinaryExpression
            {
                OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
            } && left.TableAlias != right.TableAlias
                && ((left.TableAlias == alias && left.Name == name) || (right.TableAlias == alias && right.Name == name));
        }
    }
}
