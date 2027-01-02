#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Moves ancestor values projected by a nested collection through the intervening join.</summary>
internal static class OpenEdgeNestedProjection
{
    internal static SelectExpression Lift(SelectExpression collection, HashSet<string> parents, ISqlExpressionFactory sql)
    {
        for (int index = 1; index < collection.Tables.Count; index++)
        {
            if (collection.Tables[index] is not (LeftJoinExpression or InnerJoinExpression or OuterApplyExpression or CrossApplyExpression)
                || collection.Tables[index] is not JoinExpressionBase
                {
                    Table: SelectExpression
                    {
                        Alias: { } alias, Tables: [TableExpression child], IsDistinct: false,
                        GroupBy.Count: 0, Having: null, Limit: null, Offset: null, Orderings.Count: 0
                    } nested
                } join || parents.Contains(child.Alias) || parents.Contains(alias))
            {
                continue;
            }

            ProjectionExpression[]? projections = null;
            Dictionary<string, SqlExpression> lifted = new Dictionary<string, SqlExpression>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < nested.Projection.Count; i++)
            {
                ProjectionExpression item = nested.Projection[i];
                if (item.Expression is not ColumnExpression column || !parents.Contains(column.TableAlias))
                {
                    continue;
                }

                // Even a non-nullable value on the ancestor has to be null when
                // no row survives the left join. Test a child marker at each level.
                SqlExpression one = sql.ApplyDefaultTypeMapping(sql.Constant(1));
                projections ??= [.. nested.Projection];
                projections[i] = item.Update(one);
                ColumnExpression marker = new ColumnExpression(item.Alias, alias, one.Type, one.TypeMapping, true);
                lifted.Add(item.Alias, join is LeftJoinExpression or OuterApplyExpression
                    ? sql.Case([new CaseWhenClause(sql.IsNotNull(marker), column)], null)
                    : column);
            }

            // A nested collection may repeat an equality between the current
            // row and its parent. Every surviving row already satisfies it,
            // including EF's null compensation. Never remove a child filter.
            SqlExpression? filter = nested.Predicate;
            if (join is OuterApplyExpression or CrossApplyExpression
                && filter != null && collection.Predicate is { } required
                && OpenEdgeCorrelatedApply.Equality(filter, sql) is
                    { Left: ColumnExpression left, Right: ColumnExpression right }
                && !string.Equals(left.TableAlias, child.Alias, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(right.TableAlias, child.Alias, StringComparison.OrdinalIgnoreCase)
                && OpenEdgeCorrelatedApply.Conjuncts(required).Contains(filter))
            {
                filter = null;
            }
            else if (join is OuterApplyExpression or CrossApplyExpression
                && collection.Tables[0] is TableExpression current && ReferenceEquals(current.Table, child.Table)
                && collection.Predicate is { } condition && filter is SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal, Left: ColumnExpression first, Right: ColumnExpression second
                } equality)
            {
                // Two copies of the same table may use the same key to match
                // the parent. The first key is already equal to the parent and
                // non-null on every surviving row. Join the second copy to it.
                (ColumnExpression local, ColumnExpression ancestor) = first.TableAlias == child.Alias
                    ? (first, second) : (second, first);
                if (local.TableAlias == child.Alias && parents.Contains(ancestor.TableAlias)
                    && !string.Equals(current.Alias, child.Alias, StringComparison.OrdinalIgnoreCase))
                {
                    ColumnExpression key = new ColumnExpression(local.Name, current.Alias, local.Type,
                        local.TypeMapping, local.IsNullable);
                    SqlExpression match = first == local ? equality.Update(key, ancestor) : equality.Update(ancestor, key);
                    if (OpenEdgeCorrelatedApply.Conjuncts(condition).Contains(match))
                    {
                        filter = sql.Equal(key, local);
                    }
                }
            }

            if (projections != null || filter != nested.Predicate)
            {
                SelectExpression source = nested.Update(nested.Tables, filter, [], null,
                    projections ?? nested.Projection, [], null, null);
                TableExpressionBase[] tables = [.. collection.Tables];
                tables[index] = join switch
                {
                    OuterApplyExpression outer => outer.Update(source),
                    CrossApplyExpression cross => cross.Update(source),
                    PredicateJoinExpressionBase predicate => predicate.Update(source, predicate.JoinPredicate),
                    _ => throw new InvalidOperationException()
                };
                SelectExpression updated = collection.Update(tables, collection.Predicate, collection.GroupBy, null,
                    collection.Projection, [], null, null);
                collection = lifted.Count == 0 ? updated : new OpenEdgeApplyLiftedColumns(alias, lifted).Rewrite(updated);
                // With ancestor values removed, the remaining APPLY can be
                // translated in its immediate parent's scope.
                if (join is OuterApplyExpression or CrossApplyExpression)
                {
                    collection = OpenEdgeCorrelatedApply.Rewrite(collection, sql);
                }
            }
        }

        return collection;
    }
}
