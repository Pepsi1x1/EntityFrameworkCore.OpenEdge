#nullable enable

using System;
using System.Globalization;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>Builds integer and enum masks using the signed remainder available in OpenEdge SQL.</summary>
    internal sealed class OpenEdgeBitwiseExpressions(ISqlExpressionFactory sql)
    {
        internal static bool IsBitwise(SqlBinaryExpression expression)
            => expression.OperatorType is ExpressionType.And or ExpressionType.Or or ExpressionType.ExclusiveOr;

        internal SqlExpression Translate(SqlBinaryExpression expression)
        {
            Type type = expression.Type;
            if (expression.Left is SqlConstantExpression { Value: null }
                || expression.Right is SqlConstantExpression { Value: null })
            {
                // A bare NULL is invalid in comparison operands. OpenEdge folds
                // CAST(NULL AS INT) > 0 to true in WHERE, while NULLIF honours UNKNOWN.
                SqlExpression one = sql.Constant(1);
                return sql.Function("NULLIF", [one, one], true, [false, false], type, expression.TypeMapping);
            }

            if (type == typeof(bool))
            {
                return this.Combine(expression.OperatorType, expression.Left, expression.Right);
            }

            Type scalar = type.IsEnum ? Enum.GetUnderlyingType(type) : type;
            int bits = scalar == typeof(long) ? 64 : 32;
            SqlExpression zero = sql.Constant(0L);
            SqlExpression? sum = null;

            // Work per bit so that nested masks do not recursively expand the whole
            // integer. Constant AND masks normally require only one or two terms.
            for (int bit = 0; bit < bits; bit++)
            {
                SqlExpression predicate = this.TestBit(expression, bit);
                if (predicate is SqlConstantExpression { Value: false })
                {
                    continue;
                }

                long weight = bit == bits - 1 ? -(1L << bit) : 1L << bit;
                SqlExpression value = sql.Constant(weight);
                SqlExpression term;
                if (predicate is SqlConstantExpression { Value: true })
                {
                    term = value;
                }
                else
                {
                    CaseWhenClause clause = new CaseWhenClause(predicate, value);
                    term = sql.Case([clause], zero);
                }

                sum = sum == null ? term : sql.Add(sum, term);
            }

            SqlExpression result = sql.Convert(sum ?? zero, type, expression.TypeMapping);
            if (expression.Left is ColumnExpression { IsNullable: true }
                || expression.Right is ColumnExpression { IsNullable: true })
            {
                SqlExpression left = sql.IsNotNull(expression.Left);
                SqlExpression right = sql.IsNotNull(expression.Right);
                SqlExpression present = sql.AndAlso(left, right);
                CaseWhenClause whenPresent = new CaseWhenClause(present, result);
                return sql.Case([whenPresent], null);
            }

            return result;
        }

        private SqlExpression TestBit(SqlExpression expression, int bit)
        {
            if (expression is SqlConstantExpression { Value: not null } constant)
            {
                long number = Convert.ToInt64(constant.Value, CultureInfo.InvariantCulture);
                return sql.Constant((number & (1L << bit)) != 0);
            }

            if (expression is SqlUnaryExpression { OperatorType: ExpressionType.Convert, Operand: SqlBinaryExpression source }
                && IsBitwise(source))
            {
                return this.TestBit(source, bit);
            }

            if (expression is SqlBinaryExpression binary && IsBitwise(binary))
            {
                SqlExpression a = this.TestBit(binary.Left, bit);
                SqlExpression b = this.TestBit(binary.Right, bit);
                return this.Combine(binary.OperatorType, a, b);
            }

            SqlExpression zero = sql.Constant(0L);
            SqlExpression operand = sql.Convert(expression, typeof(long));
            if (bit == 63)
            {
                return sql.LessThan(operand, zero);
            }

            long mask = 1L << bit;
            SqlExpression remainder = operand;
            if (bit < 62)
            {
                SqlExpression modulus = sql.Constant(mask * 2);
                remainder = sql.Function("MOD", [operand, modulus], true, [true, false], typeof(long));
            }

            if (bit == 0)
            {
                return sql.NotEqual(remainder, zero);
            }

            // MOD keeps the sign of its dividend. For two's complement values, the
            // selected bit is set on [mask, 2*mask) and on [-mask, 0).
            SqlExpression positive = sql.Constant(mask);
            SqlExpression negative = sql.Constant(-mask);
            SqlExpression high = sql.GreaterThanOrEqual(remainder, positive);
            SqlExpression low = sql.GreaterThanOrEqual(remainder, negative);
            SqlExpression belowZero = sql.LessThan(remainder, zero);
            SqlExpression negativeBit = sql.AndAlso(low, belowZero);
            return sql.OrElse(high, negativeBit);
        }

        private SqlExpression Combine(ExpressionType operation, SqlExpression left, SqlExpression right)
        {
            if (left is SqlConstantExpression { Value: bool })
            {
                (left, right) = (right, left);
            }

            if (right is SqlConstantExpression { Value: bool value })
            {
                return operation switch
                {
                    ExpressionType.And => value ? left : right,
                    ExpressionType.Or => value ? right : left,
                    _ => value ? sql.Not(left) : left
                };
            }

            if (operation == ExpressionType.ExclusiveOr)
            {
                return sql.NotEqual(left, right);
            }

            return operation == ExpressionType.And ? sql.AndAlso(left, right) : sql.OrElse(left, right);
        }
    }
}
