#nullable enable

using System;
using System.Globalization;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Computes a page by element rank when filtering or sorting changes the original positions.</summary>
internal static class OpenEdgePrimitiveArrayRank
{
    internal static SqlExpression? Translate(SelectExpression page, SqlExpression predicate,
        string alias, string name, ISqlExpressionFactory sql)
    {
        if (page.Orderings is not [OrderingExpression order] || page is { Offset: null, Limit: null }
            || page.Offset is not (null or SqlConstantExpression { Value: int })
            || page.Limit is not (null or SqlConstantExpression { Value: int }))
        {
            return null;
        }

        SqlExpression? filter = null;
        if (predicate is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } both)
        {
            predicate = both.Left;
            filter = both.Right;
        }

        if (predicate is not SqlBinaryExpression
            {
                OperatorType: ExpressionType.LessThan, Left: ColumnExpression ordinal,
                Right: SqlUnaryExpression { OperatorType: ExpressionType.Convert, Operand: SqlFunctionExpression
                {
                    Name: OpenEdgeJsonFunctions.FUNCTION_NAME, TypeMapping: { } text,
                    Arguments: [ColumnExpression document, SqlConstantExpression { Value: "#" }]
                } }
            } || ordinal.TableAlias != alias || ordinal.Name != name
            || document.TypeMapping?.ElementTypeMapping is not RelationalTypeMapping element
            || element.ClrType != typeof(int) || !OpenEdgePrimitiveCollection.IsBoundedArray(document))
        {
            return null;
        }

        // Match only the original typed lookup. A computed key or a projection
        // with a conversion could impose a different order on the same tokens.
        JsonScalarExpression scalar = new JsonScalarExpression(
            document, [new PathSegment(ordinal)], typeof(int), element, nullable: true);
        SqlExpression value = OpenEdgeJsonScalar.Read(scalar, document, sql, text);
        bool natural = order.IsAscending && ordinal.Equals(order.Expression);
        if (natural ? filter == null : !value.Equals(order.Expression))
        {
            return null;
        }

        string request = natural ? "@N" : order.IsAscending ? "@A" : "@D";
        bool sensitive = false;
        if (filter != null)
        {
            if (filter is not SqlBinaryExpression comparison)
            {
                return null;
            }

            bool reverse = value.Equals(comparison.Right);
            SqlExpression operand = reverse ? comparison.Left : comparison.Right;
            if (!value.Equals(reverse ? comparison.Right : comparison.Left)
                || operand is not SqlConstantExpression { Value: int number } threshold
                || threshold.TypeMapping?.Converter != null
                || OpenEdgeJsonArrayCount.Operator(comparison.OperatorType, reverse) is not string operation)
            {
                return null;
            }

            request += ":" + operation + ":" + number.ToString(CultureInfo.InvariantCulture);
            sensitive = threshold.IsSensitive;
        }

        SqlExpression prefix = sql.Constant(request + "/", sensitive, text);
        SqlExpression index = sql.Convert(ordinal, typeof(string), text);
        SqlExpression pointer = sql.Add(prefix, index, text);
        SqlExpression token = OpenEdgeJsonScalar.Lookup(document, pointer, sql, text);
        SqlExpression rank = sql.Convert(token, typeof(int), ordinal.TypeMapping);

        // The function returns a one-based rank or zero for an absent or
        // filtered element. This also replaces the original array length check.
        int skip = page.Offset is SqlConstantExpression { Value: int offset } ? Math.Max(0, offset) : 0;
        bool hidden = page.Offset is SqlConstantExpression { IsSensitive: true };
        SqlExpression start = sql.Constant(skip, hidden, ordinal.TypeMapping);
        SqlExpression lower = sql.GreaterThan(rank, start);
        if (page.Limit is not SqlConstantExpression { Value: int take } limit)
        {
            return lower;
        }

        long end = (long)skip + Math.Max(0, take);
        int bounded = (int)Math.Min(end, int.MaxValue);
        SqlExpression stop = sql.Constant(bounded, hidden || limit.IsSensitive, ordinal.TypeMapping);
        SqlExpression upper = sql.LessThanOrEqual(rank, stop);
        return sql.AndAlso(lower, upper);
    }
}
