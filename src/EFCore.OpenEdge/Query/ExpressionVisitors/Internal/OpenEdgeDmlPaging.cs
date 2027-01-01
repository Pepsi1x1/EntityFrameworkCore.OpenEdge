#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Ensures a key page is selected before OpenEdge correlates it with the write target.</summary>
internal sealed class OpenEdgeDmlPaging : ExpressionVisitor
{
    protected override Expression VisitExtension(Expression node)
    {
        Expression visited = base.VisitExtension(node);
        if (visited is not SelectExpression { Orderings.Count: 0 } page
            || page.Offset == null && page.Limit == null || page.GroupBy.Count != 0 || page.Having != null
            || page.Tables is not [TableExpressionBase { Alias: { } alias } source])
        {
            return visited;
        }

        // OpenEdge may push the correlation into an unordered page, so Take can
        // affect every matching row. Use the full projected key to order that page.
        ITable? table = GetTable(source);
        if (table?.PrimaryKey is not { } key)
        {
            return page;
        }

        List<OrderingExpression> order = new List<OrderingExpression>(key.Columns.Count);
        foreach (IColumn column in key.Columns)
        {
            ColumnExpression? projected = page.Projection.Select(item => item.Expression).OfType<ColumnExpression>()
                .FirstOrDefault(item => item.TableAlias == alias && Projects(source, item.Name, column.Name));
            if (projected == null)
            {
                return page;
            }

            order.Add(new OrderingExpression(projected, ascending: true));
        }

        return page.Update(page.Tables, page.Predicate, page.GroupBy, page.Having, page.Projection, order, page.Offset, page.Limit);
    }

    private static ITable? GetTable(TableExpressionBase source)
        => source switch
        {
            TableExpression table => table.Table as ITable,
            SelectExpression { Tables: [TableExpressionBase inner] } => GetTable(inner),
            _ => null
        };

    private static bool Projects(TableExpressionBase source, string name, string key)
        => source switch
        {
            TableExpression => name == key,
            SelectExpression { Tables: [TableExpressionBase inner] } query
                => query.Projection.Any(item => item.Alias == name && item.Expression is ColumnExpression column
                    && column.TableAlias == inner.Alias && Projects(inner, column.Name, key)),
            _ => false
        };
}
