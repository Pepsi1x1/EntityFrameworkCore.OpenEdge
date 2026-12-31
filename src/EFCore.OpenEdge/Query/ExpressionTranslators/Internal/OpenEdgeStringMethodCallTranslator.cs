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
    /// Maps string operations to OpenEdge SQL and keeps .NET search text literal.
    /// </summary>
    public class OpenEdgeStringMethodCallTranslator(ISqlExpressionFactory sql) : IMethodCallTranslator
    {
        /// <inheritdoc />
        public virtual SqlExpression? Translate(
            SqlExpression? instance,
            MethodInfo method,
            IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (method.DeclaringType != typeof(string))
            {
                return null;
            }

            if (instance == null)
            {
                return method.Name switch
                {
                    nameof(string.IsNullOrEmpty) => this.IsEmpty(arguments[0], trim: false),
                    nameof(string.IsNullOrWhiteSpace) => this.IsEmpty(arguments[0], trim: true),
                    _ => null
                };
            }

            if (arguments.Count == 0)
            {
                return method.Name switch
                {
                    nameof(string.ToLower) => this.Text("LOWER", instance),
                    nameof(string.ToUpper) => this.Text("UPPER", instance),
                    nameof(string.TrimStart) => this.Text("LTRIM", instance),
                    nameof(string.TrimEnd) => this.Text("RTRIM", instance),
                    nameof(string.Trim) => this.Trim(instance),
                    _ => null
                };
            }

            ParameterInfo[] signature = method.GetParameters();
            if (method.Name == nameof(string.Substring))
            {
                return this.Substring(instance, arguments);
            }

            // Do not silently ignore culture or StringComparison overloads.
            if (signature[0].ParameterType != typeof(string))
            {
                return null;
            }

            return method.Name switch
            {
                nameof(string.Contains) when arguments.Count == 1 =>
                    this.LiteralLike(instance, arguments[0], prefix: true, suffix: true),
                nameof(string.StartsWith) when arguments.Count == 1 =>
                    this.LiteralLike(instance, arguments[0], prefix: false, suffix: true),
                nameof(string.EndsWith) when arguments.Count == 1 =>
                    this.LiteralLike(instance, arguments[0], prefix: true, suffix: false),
                nameof(string.IndexOf) when arguments.Count == 1 ||
                    (arguments.Count == 2 && signature[1].ParameterType == typeof(int)) =>
                    this.IndexOf(instance, arguments),
                nameof(string.Replace) when arguments.Count == 2 =>
                    this.Text("REPLACE", instance, arguments[0], arguments[1]),
                _ => null
            };
        }

        private SqlExpression LiteralLike(SqlExpression input, SqlExpression value, bool prefix, bool suffix)
        {
            SqlExpression pattern;
            if (value is SqlConstantExpression { Value: string text })
            {
                string escaped = text.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");
                string literal = (prefix ? "%" : string.Empty) + escaped + (suffix ? "%" : string.Empty);
                pattern = sql.Constant(literal);
            }
            else
            {
                // OpenEdge pads REPLACE results and does not accept a computed LIKE
                // pattern in every context. Compare dynamic text directly instead.
                SqlExpression length = this.Length(value);
                SqlExpression zero = sql.Constant(0);
                SqlExpression empty = sql.Equal(length, zero);
                SqlExpression notNull = sql.IsNotNull(input);
                SqlExpression matchesEmpty = sql.AndAlso(empty, notNull);
                SqlExpression match;
                if (!suffix)
                {
                    SqlExpression ending = this.Text("RIGHT", input, length);
                    SqlExpression equal = sql.Equal(ending, value);
                    SqlExpression totalLength = this.Length(input);
                    SqlExpression longEnough = sql.GreaterThanOrEqual(totalLength, length);
                    match = sql.AndAlso(longEnough, equal);
                }
                else
                {
                    SqlExpression position = sql.Function("LOCATE", [value, input], true, [true, true], typeof(int));
                    SqlExpression first = sql.Constant(1);
                    match = prefix ? sql.GreaterThan(position, zero) : sql.Equal(position, first);
                }

                return sql.OrElse(matchesEmpty, match);
            }

            SqlExpression escape = sql.Constant("!");
            return sql.Like(input, pattern, escape);
        }

        private SqlExpression IsEmpty(SqlExpression input, bool trim)
        {
            SqlExpression value = trim ? this.Trim(input) : input;
            SqlExpression isNull = sql.IsNull(input);
            SqlExpression length = this.Length(value);
            SqlExpression zero = sql.Constant(0);
            SqlExpression empty = sql.Equal(length, zero);
            return sql.OrElse(isNull, empty);
        }

        private SqlExpression Trim(SqlExpression input)
        {
            SqlExpression left = this.Text("LTRIM", input);
            return this.Text("RTRIM", left);
        }

        private SqlExpression Substring(SqlExpression input, IReadOnlyList<SqlExpression> arguments)
        {
            SqlExpression one = sql.Constant(1);
            SqlExpression start = sql.Add(arguments[0], one);
            SqlExpression length;
            if (arguments.Count == 2)
            {
                length = arguments[1];
            }
            else
            {
                // OpenEdge pads the two-argument SUBSTRING with trailing spaces.
                SqlExpression totalLength = this.Length(input);
                length = sql.Subtract(totalLength, arguments[0]);
            }

            return this.Text("SUBSTRING", input, start, length);
        }

        private SqlExpression IndexOf(SqlExpression input, IReadOnlyList<SqlExpression> arguments)
        {
            SqlExpression zero = sql.Constant(0);
            SqlExpression one = sql.Constant(1);
            SqlExpression start = arguments.Count == 2 ? arguments[1] : zero;
            SqlExpression offset = sql.Add(start, one);
            SqlExpression position = sql.Function(
                "LOCATE", [arguments[0], input, offset], true, [true, true, true], typeof(int));

            // LOCATE uses 1-based indexes and treats an empty search as the end of the input.
            SqlExpression length = this.Length(arguments[0]);
            SqlExpression empty = sql.Equal(length, zero);
            CaseWhenClause emptySearch = new CaseWhenClause(empty, start);
            SqlExpression index = sql.Subtract(position, one);
            return sql.Case([emptySearch], index);
        }

        private SqlExpression Length(SqlExpression input)
        {
            return sql.Function("LENGTH", [input], true, [true], typeof(int));
        }

        private SqlExpression Text(string function, params SqlExpression[] arguments)
        {
            IEnumerable<bool> propagatesNull = Enumerable.Repeat(true, arguments.Length);
            return sql.Function(function, arguments, true, propagatesNull, typeof(string));
        }
    }
}
