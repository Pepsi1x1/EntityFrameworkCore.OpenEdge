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
            if (select.Tables[index] is not (CrossApplyExpression or OuterApplyExpression)
                || select.Tables[index] is not JoinExpressionBase
                {
                    Table: SelectExpression
                    {
                        Alias: { } alias, Tables: [FromSqlExpression positions], Predicate: { } predicate,
                        Limit: null, Offset: null, GroupBy.Count: 0, Having: null, IsDistinct: false, Orderings.Count: 0
                    } collection
                } || positions.FindAnnotation(POSITION)?.Value is not string name
                || collection.Projection.Any(item => !IsScalar(item.Expression)))
            {
                continue;
            }

            // Only the zero-based positions are independent. Both the range check
            // and the projected values refer to the owner of the document.
            bool optional = select.Tables[index] is OuterApplyExpression;
            SqlExpression? present = null;
            if (optional && FindPosition(predicate, positions.Alias, name) is { } ordinal)
            {
                present = sql.IsNotNull(ordinal.MakeNullable());
            }
            else if (optional)
            {
                continue;
            }

            Dictionary<string, SqlExpression> lifted = new Dictionary<string, SqlExpression>(StringComparer.OrdinalIgnoreCase);
            foreach (ProjectionExpression projection in collection.Projection)
            {
                SqlExpression value = projection.Expression;
                if (present != null)
                {
                    value = sql.Case([new CaseWhenClause(present, value)], null);
                }

                lifted.Add(projection.Alias, value);
            }

            TableExpressionBase[] tables = [.. select.Tables];
            tables[index] = optional
                ? new LeftJoinExpression(positions, predicate)
                : new InnerJoinExpression(positions, predicate);
            SelectExpression result = select.Update(tables, select.Predicate, select.GroupBy, select.Having,
                select.Projection, select.Orderings, select.Offset, select.Limit);
            select = new OpenEdgeApplyLiftedColumns(alias, lifted).Rewrite(result);
        }

        return select;
    }

    private static ColumnExpression? FindPosition(SqlExpression predicate, string alias, string name)
        => predicate switch
        {
            SqlBinaryExpression { OperatorType: ExpressionType.LessThan, Left: ColumnExpression column }
                when column.TableAlias == alias && column.Name == name => column,
            SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } conjunction
                => FindPosition(conjunction.Left, alias, name) ?? FindPosition(conjunction.Right, alias, name),
            _ => null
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
