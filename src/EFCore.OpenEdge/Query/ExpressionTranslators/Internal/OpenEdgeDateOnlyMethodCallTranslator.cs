#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal
{
    /// <summary>
    /// Translates date arithmetic and conversions between OpenEdge DATE, TIME and TIMESTAMP.
    /// </summary>
    public class OpenEdgeDateOnlyMethodCallTranslator(ISqlExpressionFactory sql) : IMethodCallTranslator
    {
        /// <inheritdoc />
        public virtual SqlExpression? Translate(
            SqlExpression? instance,
            MethodInfo method,
            IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            Type? type = method.DeclaringType;
            if (type != typeof(DateOnly) && type != typeof(DateTime) && type != typeof(TimeOnly))
            {
                return null;
            }

            if (instance == null)
            {
                return method.Name == nameof(DateOnly.FromDateTime)
                    ? sql.Convert(arguments[0], method.ReturnType)
                    : null;
            }

            if (arguments.Count != 1)
            {
                return null;
            }

            SqlExpression argument = arguments[0];
            if (type == typeof(DateOnly) && method.Name == nameof(DateOnly.ToDateTime))
            {
                return this.CombineDateAndTime(instance, argument);
            }

            if (method.Name == nameof(DateOnly.CompareTo) && argument.Type == type)
            {
                return this.Compare(instance, argument);
            }

            SqlExpression? result = method.Name switch
            {
                nameof(DateOnly.AddYears) => this.AddInterval("SQL_TSI_YEAR", argument, instance),
                nameof(DateOnly.AddMonths) => this.AddInterval("SQL_TSI_MONTH", argument, instance),
                nameof(DateOnly.AddDays) when type == typeof(DateOnly) =>
                    this.AddInterval("SQL_TSI_DAY", argument, instance),
                nameof(DateTime.AddDays) => this.AddDuration("SQL_TSI_DAY", 86400000, argument, instance),
                nameof(DateTime.AddHours) => this.AddDuration("SQL_TSI_HOUR", 3600000, argument, instance),
                nameof(DateTime.AddMinutes) => this.AddDuration("SQL_TSI_MINUTE", 60000, argument, instance),
                nameof(DateTime.AddSeconds) => this.AddDuration("SQL_TSI_SECOND", 1000, argument, instance),
                nameof(DateTime.AddMilliseconds) => this.AddInterval("SQL_TSI_FRAC_SECOND", argument, instance),
                _ => null
            };

            return result != null && type != typeof(DateTime)
                ? sql.Convert(result, type)
                : result;
        }

        private SqlExpression Compare(SqlExpression left, SqlExpression right)
        {
            SqlExpression less = sql.LessThan(left, right);
            SqlExpression equal = sql.Equal(left, right);
            SqlExpression lower = sql.Constant(-1);
            SqlExpression zero = sql.Constant(0);
            SqlExpression higher = sql.Constant(1);
            CaseWhenClause lessThan = new CaseWhenClause(less, lower);
            CaseWhenClause equalTo = new CaseWhenClause(equal, zero);
            return sql.Case([lessThan, equalTo], higher);
        }

        private SqlExpression CombineDateAndTime(SqlExpression date, SqlExpression time)
        {
            SqlExpression unit = sql.Fragment("SQL_TSI_FRAC_SECOND");
            SqlExpression midnight = sql.Fragment("{t '00:00:00'}");
            SqlExpression milliseconds = sql.Function(
                "TIMESTAMPDIFF", [unit, midnight, time], true, [false, false, true], typeof(long));

            return this.AddInterval("SQL_TSI_FRAC_SECOND", milliseconds, date);
        }

        private SqlExpression AddDuration(string unit, int milliseconds, SqlExpression amount, SqlExpression timestamp)
        {
            // TIMESTAMPADD consumes signed 32-bit intervals. Split off the fractional part
            // to preserve milliseconds without overflowing on e.g. AddDays(30).
            if (amount is SqlConstantExpression { Value: double value } && double.IsInteger(value)
                && value is >= int.MinValue and <= int.MaxValue)
            {
                SqlExpression count = sql.Constant((int)value);
                return this.AddInterval(unit, count, timestamp);
            }

            SqlExpression whole = sql.Function("FLOOR", [amount], true, [true], typeof(int));
            SqlExpression asDouble = sql.Convert(whole, typeof(double));
            SqlExpression remainder = sql.Subtract(amount, asDouble);
            SqlExpression scale = sql.Constant((double)milliseconds);
            SqlExpression fraction = sql.Multiply(remainder, scale);
            SqlExpression intermediate = this.AddInterval(unit, whole, timestamp);
            return this.AddInterval("SQL_TSI_FRAC_SECOND", fraction, intermediate);
        }

        private SqlExpression AddInterval(string unitName, SqlExpression amount, SqlExpression date)
        {
            // Only fixed SQL_TSI tokens from the method dispatch above become fragments.
            SqlExpression unit = sql.Fragment(unitName);
            return sql.Function(
                "TIMESTAMPADD", [unit, amount, date], true, [false, true, true], typeof(DateTime));
        }
    }
}
