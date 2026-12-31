#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal
{
    /// <summary>
    /// Maps the supported numeric methods to OpenEdge SQL functions.
    /// </summary>
    public sealed class OpenEdgeMathMethodCallTranslator(ISqlExpressionFactory sql) : IMethodCallTranslator
    {
        /// <inheritdoc />
        public SqlExpression? Translate(
            SqlExpression? instance,
            MethodInfo method,
            IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            Type? type = method.DeclaringType;
            if (type != typeof(Math) && type != typeof(MathF) && type != typeof(decimal)
                && type != typeof(float) && type != typeof(double))
            {
                return null;
            }

            if (arguments.Count == 0)
            {
                return null;
            }

            SqlExpression value = arguments[0];
            Type resultType = method.ReturnType;
            switch (method.Name)
            {
                case nameof(Math.Round) when arguments.Count == 1
                    || (arguments.Count == 2 && arguments[1].Type == typeof(int)):
                    SqlExpression digits = arguments.Count == 2 ? arguments[1] : sql.Constant(0);
                    return this.Round(value, digits, resultType);

                case nameof(Math.Truncate):
                    SqlExpression absolute = this.Function("ABS", value.Type, value);
                    SqlExpression magnitude = this.Function("FLOOR", typeof(int), absolute);
                    SqlExpression sign = this.Function("SIGN", typeof(int), value);
                    SqlExpression integer = sql.Multiply(magnitude, sign);
                    return sql.Convert(integer, resultType);

                case nameof(Math.Log):
                case nameof(Math.Log2):
                case nameof(Math.Log10):
                    SqlExpression positive = this.InDomain(value, 0, null, exclusive: true);
                    SqlExpression log = this.Function("LOG10", typeof(double), positive);
                    if (method.Name != nameof(Math.Log10))
                    {
                        SqlExpression radix = arguments.Count == 2
                            ? arguments[1]
                            : sql.Constant(method.Name == nameof(Math.Log2) ? 2d : Math.E);
                        SqlExpression divisor = this.Function("LOG10", typeof(double), radix);
                        log = sql.Divide(log, divisor);
                    }

                    return resultType == typeof(double) ? log : sql.Convert(log, resultType);

                case nameof(Math.Asinh):
                case nameof(Math.Acosh):
                case nameof(Math.Atanh):
                    return this.InverseHyperbolic(method.Name, value);

                case nameof(Math.Cosh):
                case nameof(Math.Sinh):
                case nameof(Math.Tanh):
                    return this.Hyperbolic(method.Name, value);

                case nameof(Math.Atan2):
                    // OpenEdge's ATAN2 expects (x, y), while Math.Atan2 takes (y, x).
                    arguments = [arguments[1], arguments[0]];
                    break;

                case nameof(Math.Asin):
                case nameof(Math.Acos):
                    arguments = [this.InDomain(value, -1, 1, exclusive: false)];
                    break;

                case nameof(Math.Sqrt):
                    arguments = [this.InDomain(value, 0, null, exclusive: false)];
                    break;
            }

            string? function = method.Name switch
            {
                nameof(Math.Abs) => "ABS",
                nameof(Math.Sign) => "SIGN",
                nameof(Math.Ceiling) => "CEILING",
                nameof(Math.Floor) => "FLOOR",
                nameof(Math.Pow) => "POWER",
                nameof(Math.Sqrt) => "SQRT",
                nameof(Math.Exp) => "EXP",
                nameof(Math.Cos) => "COS",
                nameof(Math.Sin) => "SIN",
                nameof(Math.Tan) => "TAN",
                nameof(Math.Acos) => "ACOS",
                nameof(Math.Asin) => "ASIN",
                nameof(Math.Atan) => "ATAN",
                nameof(Math.Atan2) => "ATAN2",
                nameof(double.DegreesToRadians) => "RADIANS",
                nameof(double.RadiansToDegrees) => "DEGREES",
                _ => null
            };

            if (function == null)
            {
                return null;
            }

            Type wireType = function switch
            {
                "FLOOR" or "CEILING" or "SIGN" => typeof(int),
                // EXP produces DOUBLE. Keep its range in predicates rather than
                // narrowing values above Single.MaxValue before applying the filter.
                "ABS" or "EXP" => resultType,
                _ => typeof(double)
            };
            SqlExpression result = this.Function(function, wireType, arguments);
            return wireType == resultType ? result : sql.Convert(result, resultType);
        }

        private SqlExpression Round(SqlExpression value, SqlExpression digits, Type resultType)
        {
            // SQL ROUND breaks ties away from zero. CLR Round defaults to the even neighbour.
            Type type = resultType == typeof(float) ? typeof(double) : resultType;
            if (resultType == typeof(float))
            {
                value = sql.Convert(value, typeof(double));
            }

            SqlExpression rounded = this.Function("ROUND", type, value, digits);
            SqlExpression ten = sql.Constant(10d);
            SqlExpression scale = this.Function("POWER", typeof(double), ten, digits);
            SqlExpression difference = sql.Subtract(rounded, value);
            SqlExpression delta = sql.Multiply(difference, scale);
            SqlExpression distance = this.Function("ABS", typeof(double), delta);
            SqlExpression half = sql.Constant(0.5d);
            SqlExpression tie = sql.Equal(distance, half);
            SqlExpression scaled = sql.Multiply(rounded, scale);
            SqlExpression two = sql.Constant(2);
            SqlExpression parity = this.Function("MOD", typeof(long), scaled, two);
            SqlExpression zero = sql.Constant(0L);
            SqlExpression odd = sql.NotEqual(parity, zero);
            SqlExpression adjust = sql.AndAlso(tie, odd);
            SqlExpression even = sql.Subtract(value, difference);
            CaseWhenClause correction = new CaseWhenClause(adjust, even);
            SqlExpression result = sql.Case([correction], rounded);
            return sql.Convert(result, resultType);
        }

        private SqlExpression InverseHyperbolic(string method, SqlExpression value)
        {
            // The SQL dialect supplies LOG10, SQRT and EXP but no inverse hyperbolics.
            SqlExpression one = sql.Constant(1d);
            SqlExpression argument;
            if (method == nameof(Math.Atanh))
            {
                SqlExpression magnitude = this.Function("ABS", typeof(double), value);
                SqlExpression valid = sql.LessThan(magnitude, one);
                CaseWhenClause inDomain = new CaseWhenClause(valid, value);
                SqlExpression input = sql.Case([inDomain], null);
                SqlExpression numerator = sql.Add(one, input);
                SqlExpression denominator = sql.Subtract(one, input);
                argument = sql.Divide(numerator, denominator);
            }
            else
            {
                if (method == nameof(Math.Acosh))
                {
                    value = this.InDomain(value, 1, null, exclusive: false);
                }

                SqlExpression square = sql.Multiply(value, value);
                SqlExpression radicand = method == nameof(Math.Acosh)
                    ? sql.Subtract(square, one)
                    : sql.Add(square, one);
                SqlExpression root = this.Function("SQRT", typeof(double), radicand);
                argument = sql.Add(value, root);
            }

            SqlExpression log = this.Function("LOG10", typeof(double), argument);
            double factor = method == nameof(Math.Atanh) ? 0.5d : 1d;
            SqlExpression scale = sql.Constant(Math.Log(10) * factor);
            return sql.Multiply(log, scale);
        }

        private SqlExpression Hyperbolic(string method, SqlExpression value)
        {
            SqlExpression exp = this.Function("EXP", typeof(double), value);
            SqlExpression negative = sql.Negate(value);
            SqlExpression reciprocal = this.Function("EXP", typeof(double), negative);
            SqlExpression sum = sql.Add(exp, reciprocal);
            SqlExpression difference = sql.Subtract(exp, reciprocal);
            SqlExpression two = sql.Constant(2d);
            return method switch
            {
                nameof(Math.Cosh) => sql.Divide(sum, two),
                nameof(Math.Sinh) => sql.Divide(difference, two),
                _ => sql.Divide(difference, sum)
            };
        }

        private SqlExpression InDomain(SqlExpression value, double minimum, double? maximum, bool exclusive)
        {
            // OpenEdge may evaluate a function before an adjacent filter rejects invalid
            // operands. A NULL argument avoids raising an overflow for those rows.
            SqlExpression lower = sql.Constant(minimum);
            SqlExpression valid = exclusive ? sql.GreaterThan(value, lower) : sql.GreaterThanOrEqual(value, lower);
            if (maximum is double upper)
            {
                SqlExpression bound = sql.Constant(upper);
                SqlExpression within = sql.LessThanOrEqual(value, bound);
                valid = sql.AndAlso(valid, within);
            }

            CaseWhenClause when = new CaseWhenClause(valid, value);
            return sql.Case([when], null);
        }

        private SqlExpression Function(string name, Type resultType, params IReadOnlyList<SqlExpression> arguments)
        {
            IEnumerable<bool> nullability = Enumerable.Repeat(true, arguments.Count);
            return sql.Function(name, arguments, true, nullability, resultType);
        }
    }
}
