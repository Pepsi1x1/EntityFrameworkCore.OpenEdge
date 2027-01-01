#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Uses a single representative row for first-member expressions over an unfiltered group.</summary>
internal sealed class OpenEdgeGroupRepresentative(TableExpression table, ColumnExpression key)
{
    private IReadOnlyList<OrderingExpression>? order;
    private SelectExpression? first;

    internal static SelectExpression Rewrite(SelectExpression select, ISqlExpressionFactory sql,
        IRelationalTypeMappingSource mappings)
    {
        if (select is not
            {
                Tables: [TableExpression { Table: ITable { PrimaryKey: not null } } source],
                Predicate: null, GroupBy: [ColumnExpression key], IsDistinct: false,
                Limit: null, Offset: null, Orderings.Count: 0
            } || key.TableAlias != source.Alias)
        {
            return select;
        }

        OpenEdgeGroupRepresentative group = new OpenEdgeGroupRepresentative(source, key);
        SqlExpression? filter = null;
        SqlExpression? having = select.Having is SqlUnaryExpression { OperatorType: ExpressionType.NotEqual } nullTest
            ? OpenEdgeBoundedSubquery.Rewrite(nullTest, sql)
            : select.Having;
        if (having is ExistsExpression exists && group.CoversGroup(exists.Subquery)
            && exists.Subquery is { Projection: [] or [{ Expression: SqlConstantExpression }], Limit: null })
        {
            // A group formed from the unfiltered source always contains at least one row.
            return select.Update(select.Tables, null, select.GroupBy, null, select.Projection, [], null, null);
        }

        if (select.Having != null)
        {
            if (select.Having is not SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal or ExpressionType.NotEqual or ExpressionType.GreaterThan
                        or ExpressionType.GreaterThanOrEqual or ExpressionType.LessThan or ExpressionType.LessThanOrEqual
                } comparison || group.Read(comparison.Left) is not { } left || group.Read(comparison.Right) is not { } right)
            {
                return select;
            }

            filter = comparison.Update(left, right);
        }

        ProjectionExpression[] projections = [.. select.Projection];
        for (int index = 0; index < projections.Length; index++)
        {
            if (group.Read(projections[index].Expression) is not { } value)
            {
                return select;
            }

            projections[index] = projections[index].Update(value);
        }

        if (group.first == null || group.order == null)
        {
            return select;
        }

        // HAVING with a correlated FETCH is unsupported. Select the same row
        // for the predicate and every projected field, then apply the filter.
        SelectExpression candidates = group.first.Update(select.Tables, null, [], null, projections, [], null, null);
        RelationalTypeMapping number = mappings.GetMapping(typeof(long));
        RowNumberExpression row = new RowNumberExpression([key], group.order, number);
        if (OpenEdgeOrderedScalar.Position(candidates, row, sql, mappings) is not { } rank)
        {
            return select;
        }

        SqlExpression first = sql.Equal(rank, sql.Constant(1L, number));
        SqlExpression predicate = filter == null ? first : sql.AndAlso(first, filter);
        return select.Update(select.Tables, predicate, [], null, projections, [], null, null);
    }

    private SqlExpression? Read(SqlExpression value)
    {
        if (value.Equals(key) || value is SqlConstantExpression or SqlParameterExpression)
        {
            return value;
        }

        if (value is not ScalarSubqueryExpression
            {
                Subquery:
                {
                    Tables: [TableExpression source], Limit: SqlConstantExpression { Value: 1 },
                    Projection: [{ Expression: ColumnExpression selected }]
                } child
            } || selected.TableAlias != source.Alias || !this.CoversGroup(child))
        {
            return null;
        }

        List<OrderingExpression> orderings = [];
        foreach (OrderingExpression sort in child.Orderings)
        {
            if (sort.Expression is not ColumnExpression column || column.TableAlias != source.Alias)
            {
                return null;
            }

            orderings.Add(sort.Update(this.Local(column)));
        }

        if (this.order != null && !this.order.SequenceEqual(orderings))
        {
            // First by one order and First by another can refer to different members.
            return null;
        }

        this.first = child;
        this.order = orderings;
        return this.Local(selected);
    }

    private bool CoversGroup(SelectExpression child)
        => child is { Tables: [TableExpression candidate], GroupBy.Count: 0, Having: null, IsDistinct: false, Offset: null }
            && ReferenceEquals(candidate.Table, table.Table) && candidate.Alias != table.Alias
            && (!key.IsNullable || child.Predicate is SqlBinaryExpression { OperatorType: ExpressionType.OrElse })
            && OpenEdgeGroupedKey.MatchKey(child.Predicate, key) is { } inner
            && inner.TableAlias == candidate.Alias && inner.Name == key.Name && inner.Type == key.Type;

    private ColumnExpression Local(ColumnExpression column)
        => new ColumnExpression(column.Name, table.Alias, column.Type, column.TypeMapping, column.IsNullable);
}
