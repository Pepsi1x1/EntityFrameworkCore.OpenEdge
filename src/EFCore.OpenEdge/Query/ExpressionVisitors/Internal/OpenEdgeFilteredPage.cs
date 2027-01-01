#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Joins each parent to the ordered page of child keys that survives its exclusion filter.</summary>
internal static class OpenEdgeFilteredPage
{
    internal static SelectExpression Rewrite(SelectExpression select, SelectExpression page, string parent,
        int index, ISqlExpressionFactory sql)
    {
        if (select.Alias != null || select.IsDistinct || page.Alias is not { } alias
            || page.Tables is not [TableExpression { Table: ITable { PrimaryKey.Columns: [IColumn key] } } child]
            || page.Predicate is not { } filter || !Supports(filter, child.Alias, parent))
        {
            return select;
        }

        // The key is unique and non-null. Membership therefore keeps every
        // qualifying row once, with no effect on subsequent collection joins.
        ColumnExpression id = new ColumnExpression(key.Name, child.Alias, key, key.ProviderClrType,
            key.StoreTypeMapping, nullable: false);
        List<OrderingExpression> order = page.Orderings
            .Where(item => item.Expression is not ColumnExpression column || column.TableAlias != parent).ToList();
        if (!order.Any(item => item.Expression is ColumnExpression column && column.Name == id.Name))
        {
            order.Add(new OrderingExpression(id, ascending: true));
        }

        ProjectionExpression projection = new ProjectionExpression(id, string.Empty);
        SelectExpression keys = select.Update(page.Tables, filter, [], null, [projection], order, page.Offset, page.Limit);
        List<ProjectionExpression> projections = [.. page.Projection];
        OpenEdgeApplyJoinColumns columns = new OpenEdgeApplyJoinColumns(alias, [child.Alias], projections);
        ColumnExpression projected = (ColumnExpression)columns.Visit(id);
        SqlExpression on = sql.In(projected, keys);
        SelectExpression source = page.Update(page.Tables, null, [], null, projections, [], null, null);

        TableExpressionBase[] tables = [.. select.Tables];
        // OpenEdge can promote FETCH in the ON clause of an inner join to
        // a global row limit. A left join keeps the limit per parent. For
        // CROSS APPLY, discard precisely the rows padded by that left join.
        SqlExpression? predicate = select.Predicate;
        if (tables[index] is CrossApplyExpression)
        {
            SqlExpression matched = sql.IsNotNull(projected.MakeNullable());
            predicate = predicate == null ? matched : sql.AndAlso(predicate, matched);
        }

        tables[index] = new LeftJoinExpression(source, on);
        return select.Update(tables, predicate, select.GroupBy, select.Having,
            select.Projection, select.Orderings, select.Offset, select.Limit);
    }

    private static bool Supports(SqlExpression filter, string child, string parent)
        => filter switch
        {
            SqlBinaryExpression { OperatorType: ExpressionType.NotEqual,
                Left: ColumnExpression left, Right: ColumnExpression right }
                => left.TableAlias == child && right.TableAlias == parent
                    || left.TableAlias == parent && right.TableAlias == child,
            SqlBinaryExpression { OperatorType: ExpressionType.OrElse,
                Right: SqlUnaryExpression { OperatorType: ExpressionType.Equal, Operand: ColumnExpression column } } orElse
                => (column.TableAlias == child || column.TableAlias == parent) && Supports(orElse.Left, child, parent),
            _ => false
        };
}
