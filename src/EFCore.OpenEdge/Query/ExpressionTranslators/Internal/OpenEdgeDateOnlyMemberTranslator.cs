#nullable enable

using System;
using System.Reflection;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal
{
    /// <summary>
    /// Translates date and time components and normalizes their OpenEdge result types.
    /// </summary>
    public class OpenEdgeDateOnlyMemberTranslator(ISqlExpressionFactory sql) : IMemberTranslator
    {
        /// <inheritdoc />
        public virtual SqlExpression? Translate(
            SqlExpression? instance,
            MemberInfo member,
            Type returnType,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            Type? type = member.DeclaringType;
            if (type != typeof(DateOnly) && type != typeof(DateTime) && type != typeof(TimeOnly)
                && type != typeof(DateTimeOffset) && type != typeof(TimeSpan))
            {
                return null;
            }

            OpenEdgeTimestampExpressions clock = new OpenEdgeTimestampExpressions(sql);
            if (instance == null)
            {
                if (type == typeof(DateTimeOffset) && member.Name == nameof(DateTimeOffset.Now))
                {
                    return clock.Now();
                }

                if (member.Name == nameof(DateTime.UtcNow))
                {
                    SqlExpression now = clock.Now();
                    SqlExpression utc = clock.Utc(now);
                    return type == typeof(DateTime) ? utc : clock.AtOffset(utc, TimeSpan.Zero);
                }

                return member.Name switch
                {
                    nameof(DateTime.Now) => sql.Function("NOW", [], false, [], typeof(DateTime)),
                    nameof(DateTime.Today) => sql.Function("CURDATE", [], false, [], typeof(DateTime)),
                    _ => null
                };
            }

            if (type == typeof(DateTimeOffset) && OpenEdgeOffsetText.IsMapped(instance)
                && OpenEdgeOffsetText.Component(instance, member.Name, sql) is { } component)
            {
                return component;
            }

            if (member.Name is nameof(DateTime.Microsecond) or nameof(DateTime.Nanosecond)
                or nameof(TimeSpan.Microseconds) or nameof(TimeSpan.Nanoseconds))
            {
                return this.SubmillisecondComponent(instance,
                    member.Name is nameof(DateTime.Nanosecond) or nameof(TimeSpan.Nanoseconds));
            }

            if (type == typeof(DateTimeOffset))
            {
                if (member.Name == nameof(DateTimeOffset.UtcDateTime))
                {
                    return clock.Utc(instance);
                }

                if (member.Name == nameof(DateTimeOffset.LocalDateTime))
                {
                    SqlExpression utc = clock.Utc(instance);
                    SqlExpression now = clock.Now();
                    SqlExpression localOffset = clock.OffsetMinutes(now);
                    return clock.AddMinutes(utc, localOffset);
                }

                instance = sql.Convert(instance, typeof(DateTime));
                if (member.Name == nameof(DateTimeOffset.DateTime))
                {
                    return instance;
                }
            }

            if (type == typeof(TimeSpan) && OpenEdgeTimestampExpressions.IsMillisecondDuration(instance))
            {
                return this.DurationComponent(instance, member.Name, TimeSpan.TicksPerMillisecond);
            }

            if (OpenEdgeTimeTicks.IsDuration(instance) || OpenEdgeTimeTicks.IsClock(instance))
            {
                if (member.Name == nameof(TimeOnly.Ticks))
                {
                    return sql.Convert(instance, typeof(long));
                }

                return this.DurationComponent(instance, member.Name, 1);
            }

            if (member.Name == nameof(DateTime.Date))
            {
                SqlExpression date = sql.Convert(instance, typeof(DateOnly));
                return sql.Convert(date, typeof(DateTime));
            }

            if (member.Name == nameof(DateTime.TimeOfDay))
            {
                return clock.TimeOfDay(instance);
            }

            if (member.Name is nameof(DateTime.Millisecond) or nameof(TimeSpan.Milliseconds))
            {
                SqlExpression milliseconds = clock.Milliseconds(instance);
                SqlExpression second = sql.Constant(1000L);
                SqlExpression remainder = sql.Modulo(milliseconds, second);
                return sql.Convert(remainder, typeof(int));
            }

            if (member.Name is nameof(DateOnly.DayNumber) or nameof(DateOnly.DayOfWeek))
            {
                SqlExpression day = this.GregorianDayNumber(instance);
                if (member.Name == nameof(DateOnly.DayNumber))
                {
                    return day;
                }

                SqlExpression one = sql.Constant(1);
                SqlExpression days = sql.Add(day, one);
                SqlExpression week = sql.Constant(7);
                return sql.Modulo(days, week);
            }

            string? function = member.Name switch
            {
                nameof(DateOnly.Year) => "YEAR",
                nameof(DateOnly.Month) => "MONTH",
                nameof(DateOnly.Day) => "DAYOFMONTH",
                nameof(DateOnly.DayOfYear) => "DAYOFYEAR",
                nameof(DateTime.Hour) or nameof(TimeSpan.Hours) => "HOUR",
                nameof(DateTime.Minute) or nameof(TimeSpan.Minutes) => "MINUTE",
                nameof(DateTime.Second) or nameof(TimeSpan.Seconds) => "SECOND",
                _ => null
            };

            if (function == null)
            {
                return null;
            }

            // The wire protocol returns Int16 for all these functions except DAYOFYEAR.
            Type resultType = function == "DAYOFYEAR" ? typeof(int) : typeof(short);
            SqlExpression value = sql.Function(function, [instance], true, [true], resultType);
            if (resultType == typeof(short))
            {
                value = sql.Convert(value, typeof(int));
            }

            return value;
        }

        private SqlExpression? SubmillisecondComponent(SqlExpression instance, bool nanoseconds)
        {
            if (OpenEdgeTimeTicks.IsDuration(instance) || OpenEdgeTimeTicks.IsClock(instance))
            {
                SqlExpression ticks = sql.Convert(instance, typeof(long));
                SqlExpression remainder = new OpenEdgeTimeTicks(sql).SignedSuffix(ticks, nanoseconds ? 1 : 4);
                return nanoseconds
                    ? sql.Multiply(remainder, sql.Constant((int)TimeSpan.NanosecondsPerTick))
                    : sql.Divide(remainder, sql.Constant((int)TimeSpan.TicksPerMicrosecond));
            }

            // Native timestamps and TIMESTAMPDIFF retain milliseconds and ODBC TIME
            // retains seconds. Smaller components are zero only for non-null values.
            if (instance.TypeMapping is OpenEdgeTimestampTypeMapping or OpenEdgeTimestampTimezoneTypeMapping or OpenEdgeTimeTypeMapping
                || OpenEdgeTimestampExpressions.IsMillisecondDuration(instance))
            {
                CaseWhenClause present = new CaseWhenClause(sql.IsNotNull(instance), sql.Constant(0));
                return sql.Case([present], elseResult: null);
            }

            return null;
        }

        private SqlExpression? DurationComponent(SqlExpression instance, string member, long ticksPerUnit)
        {
            SqlExpression duration = sql.Convert(instance, typeof(long));
            if (member == nameof(TimeSpan.TotalDays))
            {
                SqlExpression total = sql.Convert(duration, typeof(double));
                SqlExpression day = sql.Constant((double)(TimeSpan.TicksPerDay / ticksPerUnit));
                return sql.Divide(total, day);
            }

            if (ticksPerUnit == 1)
            {
                duration = OpenEdgeTimeTicks.IsDuration(instance)
                    ? new OpenEdgeTimeTicks(sql).WholeMilliseconds(duration)
                    : sql.Divide(duration, sql.Constant(TimeSpan.TicksPerMillisecond));
                ticksPerUnit = TimeSpan.TicksPerMillisecond;
            }

            if (member == nameof(TimeSpan.Days))
            {
                SqlExpression day = sql.Constant(TimeSpan.TicksPerDay / ticksPerUnit);
                SqlExpression days = sql.Divide(duration, day);
                return sql.Convert(days, typeof(int));
            }

            (long period, long unit) = member switch
            {
                nameof(TimeSpan.Hours) or nameof(TimeOnly.Hour) => (TimeSpan.TicksPerDay, TimeSpan.TicksPerHour),
                nameof(TimeSpan.Minutes) or nameof(TimeOnly.Minute) => (TimeSpan.TicksPerHour, TimeSpan.TicksPerMinute),
                nameof(TimeSpan.Seconds) or nameof(TimeOnly.Second) => (TimeSpan.TicksPerMinute, TimeSpan.TicksPerSecond),
                nameof(TimeSpan.Milliseconds) or nameof(TimeOnly.Millisecond) => (TimeSpan.TicksPerSecond, TimeSpan.TicksPerMillisecond),
                _ => (0L, 0L)
            };
            if (period == 0)
            {
                return null;
            }

            // A duration stored as BIGINT can be negative or exceed 24 hours.
            // Take the signed remainder first so the final component fits in Int32.
            SqlExpression cycle = sql.Constant(period / ticksPerUnit);
            SqlExpression remainder = sql.Modulo(duration, cycle);
            SqlExpression divisor = sql.Constant(unit / ticksPerUnit);
            SqlExpression value = sql.Divide(remainder, divisor);
            return sql.Convert(value, typeof(int));
        }

        private SqlExpression GregorianDayNumber(SqlExpression instance)
        {
            // OpenEdge switches to the Julian calendar for historical dates. .NET uses
            // Gregorian leap years throughout, including for default(DateOnly).
            SqlExpression year = sql.Function("YEAR", [instance], true, [true], typeof(short));
            SqlExpression integerYear = sql.Convert(year, typeof(int));
            SqlExpression one = sql.Constant(1);
            SqlExpression years = sql.Subtract(integerYear, one);
            SqlExpression length = sql.Constant(365);
            SqlExpression days = sql.Multiply(years, length);
            foreach (int divisor in new[] { 4, 100, 400 })
            {
                SqlExpression cycle = sql.Constant(divisor);
                SqlExpression adjustment = sql.Divide(years, cycle);
                days = divisor == 100 ? sql.Subtract(days, adjustment) : sql.Add(days, adjustment);
            }

            SqlExpression day = sql.Function("DAYOFYEAR", [instance], true, [true], typeof(int));
            SqlExpression offset = sql.Subtract(day, one);
            return sql.Add(days, offset);
        }
    }
}
