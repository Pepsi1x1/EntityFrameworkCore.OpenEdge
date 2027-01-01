using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>
    /// Distinguishes SQL predicates from BIT-valued expressions in the EF query tree.
    /// </summary>
    internal static class OpenEdgeSearchCondition
    {
        internal static bool RequiresScalarProjection(SqlFunctionExpression function)
            => function is { IsBuiltIn: true, Name: "COALESCE", Arguments: [ScalarSubqueryExpression, _] };

        internal static bool IsPredicate(SqlExpression expression)
        {
            return expression switch
            {
                ExistsExpression or InExpression or LikeExpression => true,
                SqlBinaryExpression binary => binary.OperatorType is ExpressionType.AndAlso
                    or ExpressionType.OrElse or ExpressionType.Equal or ExpressionType.NotEqual
                    or ExpressionType.GreaterThan or ExpressionType.GreaterThanOrEqual
                    or ExpressionType.LessThan or ExpressionType.LessThanOrEqual,
                SqlUnaryExpression unary => unary.OperatorType is ExpressionType.Equal
                    or ExpressionType.NotEqual or ExpressionType.Not,
                _ => false
            };
        }
    }
}
