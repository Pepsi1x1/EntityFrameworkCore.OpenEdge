#nullable enable

using System;
using System.Globalization;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal
{
    /// <summary>Composes OpenEdge timestamp and time zone expressions with explicit CLR units.</summary>
    internal sealed class OpenEdgeTimestampExpressions(ISqlExpressionFactory sql)
    {
        private static readonly RelationalTypeMapping MillisecondDuration = CreateDurationMapping();

        private static RelationalTypeMapping CreateDurationMapping()
        {
            LongTypeMapping milliseconds = new LongTypeMapping("bigint");
            ValueConverter<TimeSpan, long> duration = new ValueConverter<TimeSpan, long>(
                value => value.Ticks / TimeSpan.TicksPerMillisecond,
                value => TimeSpan.FromMilliseconds(value));
            return (RelationalTypeMapping)milliseconds.WithComposedConverter(duration);
        }

        internal SqlExpression TimeOfDay(SqlExpression timestamp)
        {
            // Returning a SQL TIME through ODBC loses the fractional component.
            SqlExpression midnight = sql.Convert(timestamp, typeof(DateOnly));
            return this.Elapsed(midnight, timestamp);
        }

        internal static bool IsMillisecondDuration(SqlExpression expression)
            => expression.TypeMapping?.Converter == MillisecondDuration.Converter;

        internal SqlExpression Elapsed(SqlExpression start, SqlExpression end)
        {
            if (start.Type == typeof(DateTimeOffset))
            {
                start = this.Utc(start);
                end = this.Utc(end);
            }

            SqlExpression unit = sql.Fragment("SQL_TSI_FRAC_SECOND");
            return sql.Function("TIMESTAMPDIFF", [unit, start, end], true, [false, true, true],
                typeof(TimeSpan), MillisecondDuration);
        }

        internal SqlExpression Shift(SqlExpression timestamp, SqlExpression duration, bool subtract)
        {
            SqlExpression milliseconds = this.DurationMilliseconds(duration);
            if (subtract)
            {
                milliseconds = sql.Negate(milliseconds);
            }

            return this.ShiftMilliseconds(timestamp, milliseconds);
        }

        internal SqlExpression ShiftMilliseconds(SqlExpression timestamp, SqlExpression milliseconds)
        {
            // TIMESTAMPADD accepts signed 32-bit counts. Both the day count and
            // the signed remainder fit even when the total milliseconds do not.
            SqlExpression day = sql.Constant(TimeSpan.MillisecondsPerDay);
            SqlExpression days = sql.Divide(milliseconds, day);
            SqlExpression remainder = sql.Modulo(milliseconds, day);
            bool zoned = timestamp.Type == typeof(DateTimeOffset);
            SqlExpression local = zoned ? sql.Convert(timestamp, typeof(DateTime)) : timestamp;
            SqlExpression shifted = this.AddInterval("SQL_TSI_DAY", days, local);
            shifted = this.AddInterval("SQL_TSI_FRAC_SECOND", remainder, shifted);
            if (!zoned)
            {
                return shifted;
            }

            // The timestamp functions return a local wall clock without an offset.
            // TO_CHAR separates the sign from the hours with a space.
            SqlExpression zone = this.OffsetText(timestamp);
            SqlExpression space = sql.Constant(" ");
            SqlExpression empty = sql.Constant(string.Empty);
            SqlExpression suffix = sql.Function("REPLACE", [zone, space, empty], true, [true, false, false], typeof(string));
            return this.AtOffset(shifted, suffix);
        }

        private SqlExpression DurationMilliseconds(SqlExpression duration)
        {
            if (duration is SqlParameterExpression or SqlConstantExpression)
            {
                // Bind the duration as an interval, including negative values and whole days.
                duration = sql.ApplyTypeMapping(duration, MillisecondDuration);
            }

            if (IsMillisecondDuration(duration))
            {
                return sql.Convert(duration, typeof(long));
            }

            if (duration.TypeMapping?.Converter is TimeSpanToTicksConverter)
            {
                SqlExpression ticks = sql.Convert(duration, typeof(long));
                SqlExpression divisor = sql.Constant(TimeSpan.TicksPerMillisecond);
                return sql.Divide(ticks, divisor);
            }

            // A mapped SQL TIME column represents the elapsed time since midnight.
            return this.Milliseconds(duration);
        }

        internal SqlExpression Now()
            => sql.Function("SYSTIMESTAMP_TZ", [], false, [], typeof(DateTimeOffset), OpenEdgeTimestampTimezoneTypeMapping.Default);

        internal SqlExpression Utc(SqlExpression timestamp)
        {
            if (OpenEdgeOffsetText.IsMapped(timestamp))
            {
                return OpenEdgeOffsetText.Utc(timestamp, sql);
            }

            SqlExpression local = sql.Convert(timestamp, typeof(DateTime));
            SqlExpression minutes = this.OffsetMinutes(timestamp);
            SqlExpression inverse = sql.Negate(minutes);
            return this.AddMinutes(local, inverse);
        }

        internal SqlExpression AtOffset(SqlExpression dateTime, TimeSpan offset)
        {
            string sign = offset < TimeSpan.Zero ? "-" : "+";
            string zone = offset.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            SqlExpression suffix = sql.Constant(sign + zone);
            return this.AtOffset(dateTime, suffix);
        }

        private SqlExpression AtOffset(SqlExpression dateTime, SqlExpression suffix)
        {
            SqlExpression date = sql.Convert(dateTime, typeof(string));
            SqlExpression text = sql.Add(date, suffix);
            return sql.Function("TO_TIMESTAMP_TZ", [text], true, [true], typeof(DateTimeOffset),
                OpenEdgeTimestampTimezoneTypeMapping.Default);
        }

        internal SqlExpression AddMinutes(SqlExpression timestamp, SqlExpression count)
            => this.AddInterval("SQL_TSI_MINUTE", count, timestamp);

        private SqlExpression AddInterval(string token, SqlExpression count, SqlExpression timestamp)
        {
            SqlExpression unit = sql.Fragment(token);
            if (count.Type != typeof(int))
            {
                count = sql.Convert(count, typeof(int));
            }

            return sql.Function("TIMESTAMPADD", [unit, count, timestamp], true, [false, true, true], typeof(DateTime));
        }

        internal SqlExpression Difference(string token, SqlExpression start, SqlExpression end)
        {
            SqlExpression unit = sql.Fragment(token);
            return sql.Function("TIMESTAMPDIFF", [unit, start, end], true, [false, true, true], typeof(long));
        }

        internal SqlExpression Milliseconds(SqlExpression value)
        {
            SqlExpression midnight = value.Type == typeof(DateTime)
                ? sql.Convert(value, typeof(DateOnly))
                : sql.Fragment("{t '00:00:00'}");
            return this.Difference("SQL_TSI_FRAC_SECOND", midnight, value);
        }

        private SqlExpression OffsetText(SqlExpression timestamp)
        {
            SqlExpression pattern = sql.Constant("TZH:TZM");
            return sql.Function("TO_CHAR", [timestamp, pattern], true, [true, false], typeof(string));
        }

        internal SqlExpression OffsetMinutes(SqlExpression timestamp)
        {
            if (OpenEdgeOffsetText.IsMapped(timestamp))
            {
                return OpenEdgeOffsetText.OffsetMinutes(timestamp, sql);
            }

            // TZH contains a sign separated by a space from the two-hour digits.
            SqlExpression text = this.OffsetText(timestamp);
            SqlExpression one = sql.Constant(1);
            SqlExpression two = sql.Constant(2);
            SqlExpression three = sql.Constant(3);
            SqlExpression prefix = sql.Function("LEFT", [text, one], true, [true, false], typeof(string));
            SqlExpression hours = sql.Function("SUBSTRING", [text, three, two], true, [true, false, false], typeof(string));
            SqlExpression minutes = sql.Function("RIGHT", [text, two], true, [true, false], typeof(string));
            SqlExpression h = sql.Convert(hours, typeof(int));
            SqlExpression m = sql.Convert(minutes, typeof(int));
            SqlExpression sixty = sql.Constant(60);
            SqlExpression total = sql.Multiply(h, sixty);
            SqlExpression amount = sql.Add(total, m);
            SqlExpression negative = sql.Constant("-");
            SqlExpression isNegative = sql.Equal(prefix, negative);
            SqlExpression inverse = sql.Negate(amount);
            CaseWhenClause clause = new CaseWhenClause(isNegative, inverse);
            return sql.Case([clause], amount);
        }
    }
}
