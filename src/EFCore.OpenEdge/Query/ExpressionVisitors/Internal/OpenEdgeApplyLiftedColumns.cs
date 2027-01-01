#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Retains the child alias scope when substituting references to projected parent columns.</summary>
internal sealed class OpenEdgeApplyLiftedColumns(string alias, Dictionary<string, SqlExpression> lifted) : ExpressionVisitor
{
    internal SelectExpression Rewrite(SelectExpression select)
        => (SelectExpression)base.VisitExtension(select);

    protected override Expression VisitExtension(Expression node)
    {
        if (node is SelectExpression nested && nested.Tables.Any(source => string.Equals(
            source is JoinExpressionBase join ? join.Table.Alias : source.Alias, alias, StringComparison.OrdinalIgnoreCase)))
        {
            return node;
        }

        return node is ColumnExpression column && column.TableAlias == alias
            && lifted.TryGetValue(column.Name, out SqlExpression? replacement)
                ? replacement
                : base.VisitExtension(node);
    }
}
