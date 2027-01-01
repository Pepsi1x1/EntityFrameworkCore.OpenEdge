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
    internal static SelectExpression Unwrap(SelectExpression source)
    {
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
