#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Joins each parent to the ordered page of child keys that survives its correlated filter.</summary>
internal static class OpenEdgeFilteredPage
{
    internal static SelectExpression Rewrite(SelectExpression select, SelectExpression page, string parent,
        int index, ISqlExpressionFactory sql)
    {
        if (select.Alias != null || select.IsDistinct || page.Alias is not { } alias
            || page.Tables is not [TableExpression { Table: ITable { PrimaryKey.Columns: [IColumn key] } } child]
            || page.Predicate is not { } filter)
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

        if (filter is SqlBinaryExpression
            {
                OperatorType: ExpressionType.LessThan or ExpressionType.LessThanOrEqual
                    or ExpressionType.GreaterThan or ExpressionType.GreaterThanOrEqual,
                Left: SqlFunctionExpression { IsBuiltIn: true, Name: "LENGTH", Arguments: [ColumnExpression left] },
                Right: SqlFunctionExpression { IsBuiltIn: true, Name: "LENGTH", Arguments: [ColumnExpression right] }
            } range)
        {
            if (select.Tables[0] is not TableExpression owner || child.Alias == parent
                || !(left.TableAlias == child.Alias && right.TableAlias == parent
                    || left.TableAlias == parent && right.TableAlias == child.Alias)
                || order is not [{ Expression: ColumnExpression sort } first] || sort.Name != id.Name
                || page.Offset != null || page.Limit is not SqlConstantExpression limit)
            {
                return select;
            }

            SqlExpression length = left.TableAlias == parent ? range.Left : range.Right;
            return JoinLengthPage(select, index, owner, page, range, length, first.IsAscending, id, limit, sql);
        }

        if (!Supports(filter, child.Alias, parent))
        {
            return select;
        }

        List<ProjectionExpression> projections = [.. page.Projection];
        OpenEdgeApplyJoinColumns columns = new OpenEdgeApplyJoinColumns(alias, [child.Alias], projections);
        ColumnExpression projected = (ColumnExpression)columns.Visit(id);
        ProjectionExpression projection = new ProjectionExpression(id, string.Empty);
        SelectExpression keys = select.Update(page.Tables, filter, [], null, [projection], order, page.Offset, page.Limit);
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

    private static SelectExpression JoinLengthPage(SelectExpression select, int index, TableExpression owner,
        SelectExpression page, SqlBinaryExpression filter, SqlExpression length, bool ascending,
        ColumnExpression id, SqlConstantExpression limit, ISqlExpressionFactory sql)
    {
        const string LENGTHS = "oe_lengths";
        const string LENGTH = "oe_length";
        const string ROWS = "oe_rows";
        if (string.Equals(id.TableAlias, LENGTHS, StringComparison.OrdinalIgnoreCase)
            || string.Equals(id.TableAlias, ROWS, StringComparison.OrdinalIgnoreCase)
            || page.Projection.Any(item => string.Equals(item.Alias, LENGTH, StringComparison.OrdinalIgnoreCase)))
        {
            return select;
        }

        // FETCH inside a correlated IN can limit the entire result when the
        // comparison uses LENGTH. Compute the child page once per distinct
        // parent length instead of counting every candidate for every parent.
        ProjectionExpression dimension = new ProjectionExpression(length, LENGTH);
        SelectExpression lengths = select.Update([owner], null, [], null, [dimension], [], null, null);
        lengths.IsDistinct = true;
        ColumnExpression value = new ColumnExpression(LENGTH, LENGTHS, length.Type, length.TypeMapping, true);
        SqlExpression eligible = filter.Left == length
            ? filter.Update(value, filter.Right) : filter.Update(filter.Left, value);
        List<ProjectionExpression> columns = new List<ProjectionExpression>();
        OpenEdgeApplyJoinColumns row = new OpenEdgeApplyJoinColumns(ROWS, [id.TableAlias], columns);
        SqlExpression current = (SqlExpression)row.Visit(id);
        SqlExpression through = ascending ? sql.LessThanOrEqual(id, current) : sql.GreaterThanOrEqual(id, current);
        SqlExpression count = sql.Function("COUNT", [sql.Fragment("*")], false, [false], typeof(int), limit.TypeMapping);
        ProjectionExpression total = new ProjectionExpression(count, string.Empty);
        SelectExpression rank = select.Update(page.Tables, sql.AndAlso(eligible, through), [], null, [total], [], null, null);
        SqlExpression inPage = sql.LessThanOrEqual(new ScalarSubqueryExpression(rank), limit);
        SqlExpression match = (SqlExpression)row.Visit(eligible);
        List<ProjectionExpression> output = page.Projection
            .Select(item => item.Update((SqlExpression)row.Visit(item.Expression))).ToList();
        output.Add(dimension.Update(value));
        SelectExpression rows = page.Update(page.Tables, null, [], null, columns, [], null, null);
        InnerJoinExpression join = new InnerJoinExpression(rows.WithAlias(ROWS), match);
        SelectExpression ranked = page.Update([lengths.WithAlias(LENGTHS), join], inPage, [], null, output, [], null, null);
        ColumnExpression parentLength = new ColumnExpression(LENGTH, page.Alias!, length.Type, length.TypeMapping, true);
        SqlExpression on = sql.Equal(length, parentLength);
        TableExpressionBase[] tables = [.. select.Tables];
        tables[index] = tables[index] is OuterApplyExpression
            ? new LeftJoinExpression(ranked, on)
            : new InnerJoinExpression(ranked, on);
        return select.Update(tables, select.Predicate, select.GroupBy, select.Having, select.Projection,
            select.Orderings, select.Offset, select.Limit);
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
