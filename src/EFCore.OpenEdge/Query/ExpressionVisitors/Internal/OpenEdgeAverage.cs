#nullable enable

using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Keeps floating-point averages at their requested precision through OpenEdge's SQL type inference.</summary>
internal static class OpenEdgeAverage
{
    internal static SqlExpression Rewrite(
        SqlFunctionExpression average, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        if (average.Type == typeof(double) && average.Arguments is [CaseExpression conditional]
            && conditional.Type == typeof(double))
        {
            // SQL numeric literals such as 1.0 are DECIMAL even when the CLR
            // branches are doubles. AVG must receive a floating-point operand.
            RelationalTypeMapping number = mappings.GetMapping(typeof(double));
            SqlExpression argument = new SqlUnaryExpression(ExpressionType.Convert, conditional, typeof(double), number);
            return average.Update(null, [argument]);
        }

        if (average.Type != typeof(decimal) || average.Arguments is not
            [
                SqlUnaryExpression
                {
                    OperatorType: ExpressionType.Convert, TypeMapping: { Precision: 18, Scale: 2, Converter: null },
                    Operand: ScalarSubqueryExpression
                    {
                        Subquery.Projection: [{ Expression: SqlFunctionExpression { IsBuiltIn: true, Name: "AVG" } }]
                    } scalar
                } conversion
            ]
            || conversion.Type != typeof(decimal) || scalar.Type != typeof(double))
        {
            return average;
        }

        // The default column scale would round each intermediate double to cents.
        // AVG over DECIMAL also caps the result at eight fractional digits. Keep
        // the floating-point averages intact until the requested decimal result.
        RelationalTypeMapping floating = mappings.GetMapping(typeof(double));
        SqlExpression result = sql.Function("AVG", [scalar], true, [false], typeof(double), floating);
        RelationalTypeMapping precise = mappings.GetMapping("decimal(32,14)");
        return new SqlUnaryExpression(ExpressionType.Convert, result, typeof(decimal), precise);
    }
}
