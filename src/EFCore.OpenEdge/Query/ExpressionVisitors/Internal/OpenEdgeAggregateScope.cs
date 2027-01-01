#nullable enable

using System.Linq;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Proves an expression can be moved into an aggregate table with no references to its parent.</summary>
internal static class OpenEdgeAggregateScope
{
    internal static bool IsLocal(SqlExpression expression, string alias, bool allowAggregates = false)
        => expression switch
        {
            ColumnExpression column => column.TableAlias == alias,
            SqlConstantExpression or SqlParameterExpression or SqlFragmentExpression { Sql: "*" } => true,
            SqlUnaryExpression unary => IsLocal(unary.Operand, alias, allowAggregates),
            SqlBinaryExpression binary => IsLocal(binary.Left, alias, allowAggregates) && IsLocal(binary.Right, alias, allowAggregates),
            SqlFunctionExpression { IsBuiltIn: true, Arguments: { } args } function
                when function.Name is "COALESCE" or "LENGTH" || allowAggregates && function.Name is "SUM" or "COUNT" or "MIN" or "MAX" or "AVG"
                => args.All(item => IsLocal(item, alias, allowAggregates)),
            _ => false
        };
}
