#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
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
            if (method.DeclaringType == typeof(Regex) && method.Name == nameof(Regex.IsMatch)
                && arguments is [SqlExpression text, SqlConstantExpression { Value: string pattern }])
            {
                // SQL lacks a general regex engine. A literal search, optionally anchored
                // to the start, has a direct LIKE equivalent. Leave regex syntax alone.
                bool anchored = pattern.StartsWith('^');
                string literal = anchored ? pattern[1..] : pattern;
                if (Regex.Escape(literal) == literal)
                {
                    SqlExpression term = sql.Constant(literal);
                    return this.LiteralLike(text, term, prefix: !anchored, suffix: true);
                }
            }

            if (method.DeclaringType == typeof(Enumerable) && arguments.Count == 1
                && arguments[0].Type == typeof(string)
                && method.Name is nameof(Enumerable.FirstOrDefault) or nameof(Enumerable.LastOrDefault))
            {
                return this.BoundaryCharacter(arguments[0], last: method.Name == nameof(Enumerable.LastOrDefault));
            }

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

            if (method.Name is nameof(string.Trim) or nameof(string.TrimStart) or nameof(string.TrimEnd))
            {
                SqlExpression? characters = arguments[0] switch
                {
                    SqlConstantExpression { Value: char[] set } => sql.Constant(new string(set)),
                    SqlExpression value when value.Type == typeof(char) => this.Character(value),
                    _ => null
                };
                if (characters == null)
                {
                    return null;
                }

                SqlExpression result = instance;
                if (method.Name != nameof(string.TrimEnd))
                {
                    result = this.Text("LTRIM", result, characters);
                }

                return method.Name == nameof(string.TrimStart)
                    ? result
                    : this.Text("RTRIM", result, characters);
            }

            if (signature[0].ParameterType == typeof(char))
            {
                arguments = arguments.Select(value => value.Type == typeof(char) ? this.Character(value) : value).ToArray();
            }
            else if (signature[0].ParameterType != typeof(string))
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

        private SqlExpression BoundaryCharacter(SqlExpression input, bool last)
        {
            SqlExpression one = sql.Constant(1);
            SqlExpression first = sql.Function("LEFT", [input, one], true, [true, false], typeof(char));
            if (!last)
            {
                return first;
            }

            // RIGHT('', 1) can return the previous row's last character on OpenEdge.
            // LEFT produces the empty value EF reads as default(char), preserving SQL NULL.
            SqlExpression length = this.Length(input);
            SqlExpression zero = sql.Constant(0);
            SqlExpression empty = sql.Equal(length, zero);
            SqlExpression right = sql.Function("RIGHT", [input, one], true, [true, false], typeof(char));
            CaseWhenClause emptyInput = new CaseWhenClause(empty, first);
            return sql.Case([emptyInput], right);
        }

        private SqlExpression Character(SqlExpression expression)
        {
            if (expression is SqlConstantExpression { Value: char value })
            {
                string character = value.ToString();
                return sql.Constant(character);
            }

            return sql.Convert(expression, typeof(string));
        }

        private SqlExpression LiteralLike(SqlExpression input, SqlExpression value, bool prefix, bool suffix)
        {
            SqlExpression pattern;
            if (value is SqlConstantExpression { Value: string text })
            {
                // OpenEdge's LIKE '%%' excludes the empty string.
                if (text.Length == 0)
                {
                    return sql.IsNotNull(input);
                }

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
            SqlExpression index = sql.Add(arguments[0], one);
            // The server can evaluate SUBSTRING before an adjacent length/position
            // filter. Clamp arguments for rows that would otherwise raise error 7487.
            SqlExpression start = sql.Function("GREATEST", [index, one], true, [true, false], typeof(int));
            SqlExpression length;
            if (arguments.Count == 2)
            {
                length = arguments[1];
            }
            else
            {
                // OpenEdge pads the two-argument SUBSTRING with trailing spaces.
                SqlExpression totalLength = this.Length(input);
                SqlExpression remaining = sql.Subtract(totalLength, arguments[0]);
                SqlExpression zero = sql.Constant(0);
                length = sql.Function("GREATEST", [remaining, zero], true, [true, false], typeof(int));
            }

            return this.Text("SUBSTRING", input, start, length);
        }

        private SqlExpression IndexOf(SqlExpression input, IReadOnlyList<SqlExpression> arguments)
        {
            SqlExpression zero = sql.Constant(0);
            SqlExpression one = sql.Constant(1);
            SqlExpression start = arguments.Count == 2 ? arguments[1] : zero;
            if (start is SqlParameterExpression)
            {
                start = sql.Convert(start, typeof(int));
            }

            // An empty search succeeds at the requested start only for non-null inputs.
            // The implicit ELSE NULL also lets EF compensate nullable comparisons.
            if (arguments[0] is SqlConstantExpression { Value: "" })
            {
                SqlExpression present = sql.IsNotNull(input);
                CaseWhenClause found = new CaseWhenClause(present, start);
                return sql.Case([found], null);
            }

            SqlExpression offset = sql.Add(start, one);
            SqlExpression position = sql.Function(
                "LOCATE", [arguments[0], input, offset], true, [true, true, true], typeof(int));

            // LOCATE uses 1-based indexes and treats an empty search as the end of the input.
            SqlExpression index = sql.Subtract(position, one);
            // Keep CASE even for a constant search string. OpenEdge's constant
            // folding raises an internal error for a naked LOCATE(...) - 1.
            SqlExpression length = this.Length(arguments[0]);
            SqlExpression empty = sql.Equal(length, zero);
            SqlExpression emptyIndex = zero;
            if (arguments[0] is not SqlConstantExpression)
            {
                SqlExpression present = sql.IsNotNull(input);
                empty = sql.AndAlso(empty, present);
                emptyIndex = start;
            }

            CaseWhenClause emptySearch = new CaseWhenClause(empty, emptyIndex);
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
