#nullable enable

using System;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Recognizes an ordered page that EF has wrapped as one side of a set operation.</summary>
internal static class OpenEdgePrimitiveSetPage
{
    internal static SelectExpression Unwrap(SelectExpression source, int? threshold)
    {
        // Only unwrap a projection. An additional page or aggregation in this
        // outer select can remove values independently of the inner page.
        if (source.Limit != null || source.Offset != null || source.GroupBy.Count != 0 || source.Having != null)
        {
            return source;
        }

        if (OrderedSkip(source, threshold) is { } ordered)
        {
            return ordered;
        }

        if (source is not
            {
                Predicate: null, Projection: [{ Expression: ColumnExpression reference }],
                Tables: [SelectExpression
                {
                    Alias: { } alias, IsDistinct: false, GroupBy.Count: 0, Having: null,
                    Projection: [ProjectionExpression projection],
                    Orderings: [{ IsAscending: true, Expression: ColumnExpression ordinal }]
                } page]
            } || reference.TableAlias != alias || projection.Alias != reference.Name
            || page is { Limit: null, Offset: null }
            || page.Limit is not (null or SqlConstantExpression { Value: int })
            || page.Offset is not (null or SqlConstantExpression { Value: int }))
        {
            return source;
        }

        // A filter before the page changes positions. Keep those cases and
        // non-ordinal orderings in their original relational form.
        if (page.Tables is [FromSqlExpression positions] && ordinal.TableAlias == positions.Alias
            && positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is string name && ordinal.Name == name
            && page.Predicate is SqlBinaryExpression { OperatorType: ExpressionType.LessThan } range
            && ordinal.Equals(range.Left))
        {
            return page;
        }

        if (page.Tables is not [ValuesExpression { RowValues: { } rows, ColumnNames: [string position, _] } values]
            || ordinal.TableAlias != values.Alias || ordinal.Name != position || page.Predicate != null
            || projection.Expression is not ColumnExpression key || key.TableAlias != values.Alias)
        {
            return source;
        }

        // Only slice an expanded list whose entries are numbered in input order.
        // Runtime elements still use EF's regular parameter binding and cache rules.
        for (int index = 0; index < rows.Count; index++)
        {
            if (rows[index].Values[0] is not SqlConstantExpression { Value: int number } || number != index)
            {
                return source;
            }
        }

        int skip = page.Offset is SqlConstantExpression { Value: int offset } ? Math.Max(0, offset) : 0;
        int take = page.Limit is SqlConstantExpression { Value: int limit } ? limit : rows.Count;
        if (skip >= rows.Count || take <= 0)
        {
            return source;
        }

        RowValueExpression[] slice = [.. rows.Skip(skip).Take(take)];
        ValuesExpression subset = values.Update(slice);
        return source.Update([subset], null, [], null, [projection], [], null, null);
    }

    private static SelectExpression? OrderedSkip(SelectExpression source, int? threshold)
    {
        if (Forwarded(source) is not { } page)
        {
            return null;
        }

        // For a count compared to m, taking k > m distinct values before
        // UNION cannot affect the comparison. Either the limit removed nothing
        // or both the limited union and the full union have more than m rows.
        if (threshold is int bound && page is
            {
                Limit: SqlConstantExpression { Value: int take }, Offset: null, IsDistinct: false,
                Orderings: [OrderingExpression order]
            } && take > bound && order.Expression.Equals(page.Projection[0].Expression)
            && Forwarded(page) is { IsDistinct: true, Limit: null, Offset: null, Orderings.Count: 0 } distinct
            && Forwarded(distinct) is { } sorted)
        {
            page = sorted;
        }

        return page is
        {
            Tables: [FromSqlExpression], IsDistinct: false, GroupBy.Count: 0, Having: null,
            Limit: null, Offset: SqlConstantExpression { Value: int },
            Predicate: SqlBinaryExpression { OperatorType: ExpressionType.LessThan },
            Orderings: [{ Expression: JsonScalarExpression key }]
        } && key.Equals(page.Projection[0].Expression) ? page : null;
    }

    private static SelectExpression? Forwarded(SelectExpression source)
        => source is
        {
            Predicate: null, GroupBy.Count: 0, Having: null,
            Tables: [SelectExpression { Alias: { } alias, Projection: [ProjectionExpression value] } child],
            Projection: [{ Expression: ColumnExpression reference }]
        } && reference.TableAlias == alias && reference.Name == value.Alias ? child : null;

    internal static SqlExpression Restrict(SelectExpression page, ColumnExpression ordinal, SqlExpression predicate,
        ISqlExpressionFactory sql)
    {
        // The position range is checked against the original array. The
        // first-occurrence test independently restricts its search to the page.
        int skip = 0;
        if (page.Offset is SqlConstantExpression { Value: int offset } start)
        {
            skip = Math.Max(0, offset);
            SqlExpression lower = sql.GreaterThanOrEqual(ordinal, start);
            predicate = sql.AndAlso(predicate, lower);
        }

        if (page.Limit is SqlConstantExpression { Value: int limit } count)
        {
            long stop = (long)skip + Math.Max(0, limit);
            int bounded = (int)Math.Min(stop, int.MaxValue);
            bool sensitive = count.IsSensitive || page.Offset is SqlConstantExpression { IsSensitive: true };
            SqlExpression upper = sql.Constant(bounded, sensitive, ordinal.TypeMapping);
            predicate = sql.AndAlso(predicate, sql.LessThan(ordinal, upper));
        }

        return predicate;
    }
}
