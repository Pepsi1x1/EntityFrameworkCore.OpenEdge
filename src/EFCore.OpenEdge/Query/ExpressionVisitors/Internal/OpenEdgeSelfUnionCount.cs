#nullable enable

using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>Recognizes an idempotent UNION when both branches already have unique rows.</summary>
    internal static class OpenEdgeSelfUnionCount
    {
        // The caller has established that all filters are identical projected correlations.
        // Under these conditions COUNT(*) over the union is a direct correlated table count.
        internal static bool CanCollapse(SelectExpression scalar, UnionExpression union)
        {
            if (!union.IsDistinct || scalar.IsDistinct || scalar.Predicate != null || scalar.Having != null
                || scalar.GroupBy.Count != 0 || scalar.Orderings.Count != 0 || scalar.Limit != null || scalar.Offset != null
                || scalar.Projection is not
                [
                    {
                        Expression: SqlFunctionExpression
                        {
                            IsBuiltIn: true, Name: "COUNT", Arguments: [SqlFragmentExpression { Sql: "*" }]
                        }
                    }
                ]
                || union.Source1.Tables is not [TableExpression { Table: ITable { PrimaryKey: { } key } } first]
                || union.Source2.Tables is not [TableExpression second]
                || !ReferenceEquals(first.Table, second.Table)
                || first.GetAnnotations().Any() || second.GetAnnotations().Any())
            {
                return false;
            }

            HashSet<string> projected = new HashSet<string>();
            for (int i = 0; i < union.Source1.Projection.Count; i++)
            {
                if (union.Source1.Projection[i].Expression is not ColumnExpression left
                    || union.Source2.Projection[i].Expression is not ColumnExpression right
                    || left.TableAlias != first.Alias || right.TableAlias != second.Alias
                    || left.Name != right.Name || left.Type != right.Type || !Equals(left.TypeMapping, right.TypeMapping))
                {
                    return false;
                }

                if (left.Type != typeof(bool))
                {
                    projected.Add(left.Name);
                }
            }

            // Removing duplicate elimination is unsafe for a partial key or an expression projection.
            return key.Columns.All(column => projected.Contains(column.Name));
        }
    }
}
