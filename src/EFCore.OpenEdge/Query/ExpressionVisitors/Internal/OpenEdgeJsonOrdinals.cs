#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Generates every possible array position for a bounded OpenEdge JSON document.</summary>
internal static class OpenEdgeJsonOrdinals
{
    internal const string POSITION = "OpenEdge:JsonOrdinal";

    internal static SelectExpression Rewrite(SelectExpression select, ISqlExpressionFactory sql)
    {
        for (int index = 1; index < select.Tables.Count; index++)
        {
            if (select.Tables[index] is OuterApplyExpression { Table: SelectExpression { Tables.Count: 2 } pair }
                && OpenEdgeJsonNestedOrdinals.Lift(select, index, pair, sql) is { } nested)
            {
                select = nested;
                index++;
                continue;
            }

            if (select.Tables[index] is not (CrossApplyExpression or OuterApplyExpression)
                || select.Tables[index] is not JoinExpressionBase
                {
                    Table: SelectExpression
                    {
                        Alias: { } alias, Tables: [FromSqlExpression positions], Predicate: { } condition,
                        GroupBy.Count: 0, Having: null, IsDistinct: false
                    } collection
                } || positions.FindAnnotation(POSITION)?.Value is not string name
                || collection.Projection.Any(item => !IsScalar(item.Expression))
                || PagePredicate(collection, condition, positions.Alias, name, sql) is not { } predicate)
            {
                continue;
            }

            // Only the zero-based positions are independent. Both the range check
            // and the projected values refer to the owner of the document.
            bool optional = select.Tables[index] is OuterApplyExpression;
            SqlExpression? present = null;
            bool empty = optional && IsEmpty(predicate);
            if (optional && !empty)
            {
                SqlExpression zero = sql.ApplyDefaultTypeMapping(sql.Constant(0));
                ColumnExpression marker = new ColumnExpression(name, positions.Alias, typeof(int), zero.TypeMapping, nullable: true);
                present = sql.IsNotNull(marker);
            }

            Dictionary<string, SqlExpression> lifted = new Dictionary<string, SqlExpression>(StringComparer.OrdinalIgnoreCase);
            foreach (ProjectionExpression projection in collection.Projection)
            {
                SqlExpression value = projection.Expression;
                if (empty)
                {
                    // A left join to an empty source contributes one NULL per
                    // projected column. OpenEdge rejects an uncorrelated ON 0 = 1.
                    SqlExpression missing = sql.Constant(null, value.Type, value.TypeMapping);
                    value = sql.Convert(missing, value.Type, value.TypeMapping);
                }
                else if (present != null)
                {
                    value = sql.Case([new CaseWhenClause(present, value)], null);
                }

                lifted.Add(projection.Alias, value);
            }

            TableExpressionBase[] tables;
            if (empty)
            {
                tables = [.. select.Tables.Where((_, position) => position != index)];
                index--;
            }
            else
            {
                tables = [.. select.Tables];
                tables[index] = optional
                    ? new LeftJoinExpression(positions, predicate)
                    : new InnerJoinExpression(positions, predicate);
            }

            IReadOnlyList<OrderingExpression> orderings = LiftOrderings(select.Orderings, collection, alias, empty, sql);
            SelectExpression result = select.Update(tables, select.Predicate, select.GroupBy, select.Having,
                select.Projection, orderings, select.Offset, select.Limit);
            select = new OpenEdgeApplyLiftedColumns(alias, lifted).Rewrite(result);
        }

        return select;
    }

    private static IReadOnlyList<OrderingExpression> LiftOrderings(IReadOnlyList<OrderingExpression> orderings,
        SelectExpression collection, string alias, bool empty, ISqlExpressionFactory sql)
    {
        if (!empty && collection.Orderings is not [{ Expression: not ColumnExpression }])
        {
            return orderings;
        }

        List<OrderingExpression> result = new List<OrderingExpression>();
        foreach (OrderingExpression order in orderings)
        {
            if (order.Expression is ColumnExpression key && key.TableAlias == alias)
            {
                // Every column from the eliminated join is constant NULL.
                // Ordering by its literal replacement is invalid on OpenEdge.
                if (empty)
                {
                    continue;
                }

                if (key.IsNullable && collection.Projection.Any(projection => projection.Alias == key.Name
                    && projection.Expression.Equals(collection.Orderings[0].Expression)))
                {
                    // The SQL generator adds NULL ordering to columns. Retain
                    // it when lifting a nullable key into a computed expression.
                    SqlExpression missing = sql.IsNull(key);
                    SqlExpression zero = sql.ApplyDefaultTypeMapping(sql.Constant(0));
                    SqlExpression one = sql.Constant(1, zero.TypeMapping);
                    SqlExpression bucket = sql.Case([new CaseWhenClause(missing, zero)], one);
                    result.Add(new OrderingExpression(bucket, order.IsAscending));
                }
            }

            result.Add(order);
        }

        return result;
    }

    private static SqlExpression? PagePredicate(SelectExpression collection, SqlExpression predicate,
        string alias, string name, ISqlExpressionFactory sql)
    {
        if (collection is { Limit: null, Offset: null, Orderings.Count: 0 })
        {
            return predicate;
        }

        // After filtering or an explicit reorder the ordinal is no longer
        // the position within the requested page.
        if (collection.Orderings is not [{ IsAscending: true, Expression: ColumnExpression ordinal }]
            || ordinal.TableAlias != alias || ordinal.Name != name
            || predicate is not SqlBinaryExpression
                { OperatorType: ExpressionType.LessThan, Left: ColumnExpression start } range
            || !ordinal.Equals(start)
            || collection.Offset is not (null or SqlConstantExpression { Value: int } or SqlParameterExpression)
            || collection.Limit is not (null or SqlConstantExpression { Value: int } or SqlParameterExpression))
        {
            return OpenEdgePrimitiveArrayRank.Translate(collection, predicate, alias, name, sql);
        }

        SqlExpression? page = null;
        SqlExpression relative = ordinal;
        SqlExpression zero = sql.Constant(0, ordinal.TypeMapping);
        if (collection.Offset is { } skip)
        {
            page = sql.GreaterThanOrEqual(ordinal, skip);
            if (collection.Limit != null)
            {
                // Subtract the nonnegative offset to avoid overflowing Skip + Take.
                SqlExpression offset = sql.Function("GREATEST", [zero, skip], false, [false, false], typeof(int), ordinal.TypeMapping);
                relative = sql.Subtract(ordinal, offset);
            }
        }

        if (collection.Limit is { } take)
        {
            SqlExpression within = sql.LessThan(relative, take);
            page = page == null ? within : sql.AndAlso(page, within);
        }

        // OpenEdge can discard a right-only range term in an outer join.
        // Make the page part of the correlated array length comparison.
        return page == null ? predicate
            : sql.LessThan(ordinal, sql.Case([new CaseWhenClause(page, range.Right)], zero));
    }

    private static bool IsEmpty(SqlExpression predicate)
        => predicate is SqlConstantExpression { Value: false }
            or SqlBinaryExpression
            {
                OperatorType: ExpressionType.Equal,
                Left: SqlConstantExpression { Value: false or 0 },
                Right: SqlConstantExpression { Value: true or 1 }
            };

    private static bool IsScalar(SqlExpression expression)
        => expression switch
        {
            ColumnExpression or SqlConstantExpression or SqlParameterExpression => true,
            SqlUnaryExpression unary => IsScalar(unary.Operand),
            SqlBinaryExpression binary => IsScalar(binary.Left) && IsScalar(binary.Right),
            SqlFunctionExpression { Name: "SUBSTRING" or "NULLIF" or "REPLACE" or OpenEdgeJsonFunctions.FUNCTION_NAME,
                Arguments: { } arguments } => arguments.All(IsScalar),
            _ => false
        };

    internal static FromSqlExpression Create(string alias, string ordinal)
    {
        // Even the densest JSON array [0,0,...] requires 2*n + 1 characters.
        // Cross-joining short digit ranges avoids a UNION branch per element.
        const int MAX_ELEMENTS = (OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH - 1) / 2;
        const int THOUSANDS = (MAX_ELEMENTS + 999) / 1000;
        string digit = Range(10);
        string thousands = Range(THOUSANDS);
        string query = $"""
            SELECT a.n + 10 * b.n + 100 * c.n + 1000 * d.n AS "{ordinal}"
            FROM ({digit}) AS a
            CROSS JOIN ({digit}) AS b
            CROSS JOIN ({digit}) AS c
            CROSS JOIN ({thousands}) AS d
            """;
        FromSqlExpression source = new FromSqlExpression(alias, query, Expression.Constant(Array.Empty<object>()));
        return (FromSqlExpression)source.AddAnnotation(POSITION, ordinal);
    }

    private static string Range(int count)
        => string.Join(" UNION ALL ", Enumerable.Range(0, count)
            .Select(value => "SELECT " + value.ToString(CultureInfo.InvariantCulture) + " AS n FROM SYSPROGRESS.SYSCALCTABLE"));
}
