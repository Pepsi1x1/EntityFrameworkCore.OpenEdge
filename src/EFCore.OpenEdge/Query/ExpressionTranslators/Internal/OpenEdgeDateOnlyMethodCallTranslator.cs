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
            if (type == typeof(DateTimeOffset) && instance != null)
            {
                OpenEdgeTimestampExpressions clock = new OpenEdgeTimestampExpressions(sql);
                if (method.Name is nameof(DateTimeOffset.ToUnixTimeMilliseconds) or nameof(DateTimeOffset.ToUnixTimeSeconds))
                {
                    string unit = method.Name == nameof(DateTimeOffset.ToUnixTimeMilliseconds)
                        ? "SQL_TSI_FRAC_SECOND"
                        : "SQL_TSI_SECOND";
                    SqlExpression epoch = sql.Constant(DateTime.UnixEpoch);
                    SqlExpression utc = clock.Utc(instance);
                    return clock.Difference(unit, epoch, utc);
                }

                if (method.Name == nameof(DateTimeOffset.ToOffset)
                    && arguments[0] is SqlConstantExpression { Value: TimeSpan offset })
                {
                    SqlExpression minutes = sql.Constant((int)offset.TotalMinutes);
                    SqlExpression utc = clock.Utc(instance);
                    SqlExpression local = clock.AddMinutes(utc, minutes);
                    return clock.AtOffset(local, offset);
                }

                return null;
            }

            if (type != typeof(DateOnly) && type != typeof(DateTime) && type != typeof(TimeOnly))
            {
                return null;
            }

            if (instance == null)
            {
                if (type == typeof(TimeOnly) && method.Name == nameof(TimeOnly.FromTimeSpan)
                    && OpenEdgeTimeTicks.IsDuration(arguments[0]))
                {
                    return new OpenEdgeTimeTicks(sql).ToClock(arguments[0]);
                }

                if (method.Name is nameof(DateOnly.FromDateTime) or nameof(TimeOnly.FromTimeSpan))
                {
                    SqlExpression converted = sql.Convert(arguments[0], method.ReturnType);
                    // Fix the source units before comparison type inference sees a
                    // BIGINT-backed TimeOnly property on the other side.
                    return method.ReturnType == typeof(TimeOnly) ? sql.ApplyDefaultTypeMapping(converted) : converted;
                }

                return null;
            }

            if (type == typeof(TimeOnly) && OpenEdgeTimeTicks.IsClock(instance))
            {
                OpenEdgeTimeTicks ticks = new OpenEdgeTimeTicks(sql);
                if (method.Name == nameof(TimeOnly.ToTimeSpan))
                {
                    return ticks.ToDuration(instance);
                }

                if (method.Name == nameof(TimeOnly.IsBetween))
                {
                    return this.IsBetween(ticks.Read(instance), ticks.Read(arguments[0]), ticks.Read(arguments[1]));
                }

                if (arguments.Count == 1)
                {
                    return method.Name switch
                    {
                        nameof(TimeOnly.Add) => ticks.Add(instance, arguments[0]),
                        nameof(TimeOnly.AddHours) => ticks.AddUnits(instance, arguments[0], TimeSpan.TicksPerHour),
                        nameof(TimeOnly.AddMinutes) => ticks.AddUnits(instance, arguments[0], TimeSpan.TicksPerMinute),
                        nameof(TimeOnly.CompareTo) when arguments[0].Type == typeof(TimeOnly)
                            => this.Compare(ticks.Read(instance), ticks.Read(arguments[0])),
                        _ => null
                    };
                }
            }

            if (type == typeof(TimeOnly) && method.Name == nameof(TimeOnly.IsBetween))
            {
                return this.IsBetween(instance, arguments[0], arguments[1]);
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
                nameof(TimeOnly.Add) when type == typeof(TimeOnly) =>
                    this.CombineDateAndTime(instance, argument),
                nameof(DateOnly.AddYears) => this.AddInterval("SQL_TSI_YEAR", argument, instance),
                nameof(DateTime.AddMonths) when type == typeof(DateTime) => this.AddMonths(instance, argument),
                nameof(DateOnly.AddMonths) => this.AddInterval("SQL_TSI_MONTH", argument, instance),
                nameof(DateOnly.AddDays) when type == typeof(DateOnly) =>
                    this.AddInterval("SQL_TSI_DAY", argument, instance),
                nameof(DateTime.AddDays) => this.AddDuration("SQL_TSI_DAY", 86400000, argument, instance),
                nameof(DateTime.AddHours) => this.AddDuration("SQL_TSI_HOUR", 3600000, argument, instance),
                nameof(DateTime.AddMinutes) => this.AddDuration("SQL_TSI_MINUTE", 60000, argument, instance),
                nameof(DateTime.AddSeconds) => this.AddDuration("SQL_TSI_SECOND", 1000, argument, instance),
                nameof(DateTime.AddMilliseconds) => this.AddMilliseconds(instance, argument),
                _ => null
            };

            return result != null && type != typeof(DateTime)
                ? sql.Convert(result, type)
                : result;
        }

        private SqlExpression IsBetween(SqlExpression instance, SqlExpression start, SqlExpression end)
        {
            SqlExpression normal = sql.LessThan(start, end);
            SqlExpression from = sql.GreaterThanOrEqual(instance, start);
            SqlExpression until = sql.LessThan(instance, end);
            SqlExpression within = sql.AndAlso(from, until);
            SqlExpression sameDay = sql.AndAlso(normal, within);
            SqlExpression crossesMidnight = sql.GreaterThan(start, end);
            SqlExpression overlaps = sql.OrElse(from, until);
            SqlExpression overnight = sql.AndAlso(crossesMidnight, overlaps);
            return sql.OrElse(sameDay, overnight);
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

        private SqlExpression AddMonths(SqlExpression timestamp, SqlExpression months)
        {
            // OpenEdge maps the last day of one month to the last day of the next.
            // Shift from day one to keep the clock intact, then clamp only when
            // the requested day does not exist in the destination month.
            SqlExpression one = sql.Constant(1);
            SqlExpression day = this.DayOfMonth(timestamp);
            SqlExpression toFirst = sql.Subtract(one, day);
            SqlExpression first = this.AddInterval("SQL_TSI_DAY", toFirst, timestamp);
            SqlExpression target = this.AddInterval("SQL_TSI_MONTH", months, first);
            SqlExpression date = sql.Convert(target, typeof(DateOnly));
            SqlExpression last = sql.Function("LAST_DAY", [date], true, [true], typeof(DateOnly));
            SqlExpression length = this.DayOfMonth(last);
            SqlExpression clamped = sql.Function("LEAST", [day, length], true, [true, true], typeof(int));
            SqlExpression offset = sql.Subtract(clamped, one);
            return this.AddInterval("SQL_TSI_DAY", offset, target);
        }

        private SqlExpression DayOfMonth(SqlExpression date)
        {
            SqlExpression day = sql.Function("DAYOFMONTH", [date], true, [true], typeof(short));
            return sql.Convert(day, typeof(int));
        }

        private SqlExpression CombineDateAndTime(SqlExpression date, SqlExpression time)
        {
            if (OpenEdgeTimeTicks.IsClock(time))
            {
                SqlExpression ticks = sql.Convert(time, typeof(long));
                SqlExpression amount = sql.Divide(ticks, sql.Constant(TimeSpan.TicksPerMillisecond));
                return this.AddInterval("SQL_TSI_FRAC_SECOND", amount, date);
            }

            if (time is SqlConstantExpression constant)
            {
                long? ticks = constant.Value switch
                {
                    TimeOnly clock => clock.Ticks,
                    TimeSpan duration => duration.Ticks,
                    _ => null
                };
                if (ticks.HasValue)
                {
                    SqlExpression amount = sql.Constant(ticks.Value / TimeSpan.TicksPerMillisecond);
                    return this.AddInterval("SQL_TSI_FRAC_SECOND", amount, date);
                }
            }

            SqlExpression unit = sql.Fragment("SQL_TSI_FRAC_SECOND");
            SqlExpression midnight = sql.Fragment("{t '00:00:00'}");
            SqlExpression milliseconds = sql.Function(
                "TIMESTAMPDIFF", [unit, midnight, time], true, [false, false, true], typeof(long));

            return this.AddInterval("SQL_TSI_FRAC_SECOND", milliseconds, date);
        }

        private SqlExpression AddMilliseconds(SqlExpression timestamp, SqlExpression amount)
        {
            if (amount is SqlConstantExpression { Value: double value } && value is >= int.MinValue and <= int.MaxValue)
            {
                return this.AddInterval("SQL_TSI_FRAC_SECOND", amount, timestamp);
            }

            OpenEdgeTimestampExpressions clock = new OpenEdgeTimestampExpressions(sql);
            SqlExpression milliseconds = sql.Convert(amount, typeof(long));
            return clock.ShiftMilliseconds(timestamp, milliseconds);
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
