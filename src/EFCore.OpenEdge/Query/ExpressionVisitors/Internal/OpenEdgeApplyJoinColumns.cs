#nullable enable

using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Exposes each local column referenced by the join predicate through the derived table.</summary>
internal sealed class OpenEdgeApplyJoinColumns(string alias, HashSet<string> locals, List<ProjectionExpression> projections)
    : ExpressionVisitor
{
    protected override Expression VisitExtension(Expression node)
    {
        if (node is not ColumnExpression column || !locals.Contains(column.TableAlias))
        {
            return base.VisitExtension(node);
        }

        ProjectionExpression? existing = projections.Find(item => item.Expression is ColumnExpression projected
            && projected.TableAlias == column.TableAlias && projected.Name == column.Name);
        if (existing == null)
        {
            int suffix = projections.Count;
            string name;
            do
            {
                name = $"oe_join_{suffix++}";
            }
            while (projections.Exists(item => string.Equals(item.Alias, name, StringComparison.OrdinalIgnoreCase)));

            existing = new ProjectionExpression(column, name);
            projections.Add(existing);
        }

        return new ColumnExpression(existing.Alias, alias, column.Type, column.TypeMapping, column.IsNullable);
    }
}
