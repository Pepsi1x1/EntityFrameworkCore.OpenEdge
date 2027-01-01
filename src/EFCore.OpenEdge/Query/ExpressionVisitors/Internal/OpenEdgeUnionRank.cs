#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Query.Sql.Internal;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Ranks nullable TPC partitions while the current concrete row is still available.</summary>
internal sealed class OpenEdgeUnionRank(string alias, Dictionary<string, ColumnExpression> columns) : ExpressionVisitor
{
    private bool _valid = true;

    internal static SelectExpression Rewrite(
        SelectExpression select, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        if (select.Tables is not [SelectExpression { Alias: { } source, Tables: [UnionExpression { IsDistinct: false } union] } wrapper]
            || select.Projection is not [.., { Expression: RowNumberExpression row } position]
            || !row.Partitions.Any(partition => partition is ColumnExpression { IsNullable: true })
            || !IsPlain(select) || !IsPlain(wrapper) || !IsPlain(union.Source1) || !IsPlain(union.Source2)
            || !IsTransparent(wrapper, union, position.Alias))
        {
            return select;
        }

        // Under an outer join OpenEdge can return NULL for a correlated count
        // evaluated against an already projected UNION. Compute it in each
        // branch while keeping the full union as the set of preceding rows.
        RelationalTypeMapping boolean = mappings.GetMapping(typeof(bool));
        OpenEdgeRowNumberPredicate rank = new OpenEdgeRowNumberPredicate(boolean);
        SqlExpression? predicate = rank.Create(select, row);
        if (predicate == null || rank.Tables is not [TableExpressionBase { Alias: { } candidate }])
        {
            return select;
        }

        SqlExpression star = sql.Fragment("*");
        SqlExpression count = sql.Function("COUNT", [star], false, [false], typeof(long), row.TypeMapping);
        ProjectionExpression total = new ProjectionExpression(count, string.Empty);
        SelectExpression? left = RankBranch(union.Source1, "oe_current_left");
        SelectExpression? right = RankBranch(union.Source2, "oe_current_right");
        if (left == null || right == null)
        {
            return select;
        }

        ProjectionExpression[] projections = [.. select.Projection];
        ColumnExpression ordinal = new ColumnExpression(position.Alias, source, typeof(long), row.TypeMapping, nullable: false);
        projections[^1] = position.Update(ordinal);
        UnionExpression ranked = union.Update(left, right).WithAlias(source);
        return select.Update([ranked], null, [], null, projections, [], null, null);

        SelectExpression? RankBranch(SelectExpression branch, string current)
        {
            if (branch.Tables is not [TableExpression table]
                || string.Equals(current, candidate, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            Dictionary<string, ColumnExpression> fields = new Dictionary<string, ColumnExpression>(StringComparer.OrdinalIgnoreCase);
            List<ProjectionExpression> items = new List<ProjectionExpression>();
            foreach (ProjectionExpression item in branch.Projection)
            {
                if (item.Expression is SqlConstantExpression)
                {
                    items.Add(item);
                    continue;
                }

                if (item.Expression is not ColumnExpression column || column.TableAlias != table.Alias)
                {
                    return null;
                }

                ColumnExpression rebound = new ColumnExpression(column.Name, current, column.Column,
                    column.Type, column.TypeMapping, column.IsNullable);
                if (!fields.TryAdd(item.Alias, rebound))
                {
                    return null;
                }

                items.Add(item.Update(rebound));
            }

            OpenEdgeUnionRank visitor = new OpenEdgeUnionRank(source, fields);
            SqlExpression comparison = (SqlExpression)visitor.Visit(predicate);
            if (!visitor._valid)
            {
                return null;
            }

            SelectExpression subquery = branch.Update(rank.Tables, comparison, [], null, [total], [], null, null);
            ScalarSubqueryExpression value = new ScalarSubqueryExpression(subquery);
            items.Add(position.Update(value));
            TableExpression renamed = table.WithAlias(current);
            return branch.Update([renamed], null, [], null, items, [], null, null);
        }
    }

    private static bool IsPlain(SelectExpression select)
        => select is { Predicate: null, Limit: null, Offset: null, Orderings.Count: 0, GroupBy.Count: 0, Having: null, IsDistinct: false };

    private static bool IsTransparent(SelectExpression wrapper, UnionExpression union, string position)
    {
        if (position.Length == 0 || wrapper.Projection.Count != union.Source1.Projection.Count
            || wrapper.Projection.Count != union.Source2.Projection.Count)
        {
            return false;
        }

        for (int i = 0; i < wrapper.Projection.Count; i++)
        {
            ProjectionExpression item = wrapper.Projection[i];
            if (item.Expression is not ColumnExpression column || column.TableAlias != union.Alias
                || item.Alias != column.Name || item.Alias != union.Source1.Projection[i].Alias
                || item.Alias != union.Source2.Projection[i].Alias
                || string.Equals(position, item.Alias, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    protected override Expression VisitExtension(Expression node)
    {
        if (node is ColumnExpression column && column.TableAlias == alias)
        {
            if (columns.TryGetValue(column.Name, out ColumnExpression? replacement))
            {
                return replacement;
            }

            this._valid = false;
        }

        return base.VisitExtension(node);
    }
}
