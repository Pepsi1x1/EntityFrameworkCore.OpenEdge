#nullable enable

using System.Linq;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Proves an expression can be moved into an aggregate table with no references to its parent.</summary>
internal static class OpenEdgeAggregateScope
{
    // Optional entities sharing a table use a CASE on their own required
    // columns. Keep the entire presence test together with its value.
    internal static string? SourceAlias(SqlExpression value)
        => value switch
        {
            ColumnExpression column => column.TableAlias,
            CaseExpression
            {
                Operand: null, ElseResult: null,
                WhenClauses: [{ Test: { } test, Result: ColumnExpression result }]
            } when IsLocal(test, result.TableAlias) => result.TableAlias,
            _ => null
        };

    internal static bool IsLocal(SqlExpression expression, string alias, bool allowAggregates = false)
        => expression switch
        {
            ColumnExpression column => column.TableAlias == alias,
            CaseExpression guarded => SourceAlias(guarded) == alias,
            SqlConstantExpression or SqlParameterExpression or SqlFragmentExpression { Sql: "*" } => true,
            SqlUnaryExpression unary => IsLocal(unary.Operand, alias, allowAggregates),
            SqlBinaryExpression binary => IsLocal(binary.Left, alias, allowAggregates) && IsLocal(binary.Right, alias, allowAggregates),
            SqlFunctionExpression { IsBuiltIn: true, Arguments: { } args } function
                when function.Name is "COALESCE" or "LENGTH" || allowAggregates && function.Name is "SUM" or "COUNT" or "MIN" or "MAX" or "AVG"
                => args.All(item => IsLocal(item, alias, allowAggregates)),
            _ => false
        };
}
