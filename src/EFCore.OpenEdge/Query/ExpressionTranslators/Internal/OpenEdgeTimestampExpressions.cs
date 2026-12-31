#nullable enable

using System;
using System.Globalization;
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
            SqlExpression unit = sql.Fragment("SQL_TSI_FRAC_SECOND");
            return sql.Function("TIMESTAMPDIFF", [unit, midnight, timestamp], true, [false, true, true],
                typeof(TimeSpan), MillisecondDuration);
        }

        internal SqlExpression Now()
            => sql.Function("SYSTIMESTAMP_TZ", [], false, [], typeof(DateTimeOffset));

        internal SqlExpression Utc(SqlExpression timestamp)
        {
            SqlExpression local = sql.Convert(timestamp, typeof(DateTime));
            SqlExpression minutes = this.OffsetMinutes(timestamp);
            SqlExpression inverse = sql.Negate(minutes);
            return this.AddMinutes(local, inverse);
        }

        internal SqlExpression AtOffset(SqlExpression dateTime, TimeSpan offset)
        {
            SqlExpression date = sql.Convert(dateTime, typeof(string));
            string sign = offset < TimeSpan.Zero ? "-" : "+";
            string zone = offset.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            SqlExpression suffix = sql.Constant(sign + zone);
            SqlExpression text = sql.Add(date, suffix);
            return sql.Function("TO_TIMESTAMP_TZ", [text], true, [true], typeof(DateTimeOffset));
        }

        internal SqlExpression AddMinutes(SqlExpression timestamp, SqlExpression count)
        {
            SqlExpression unit = sql.Fragment("SQL_TSI_MINUTE");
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

        internal SqlExpression OffsetMinutes(SqlExpression timestamp)
        {
            // TZH contains a sign separated by a space from the two-hour digits.
            SqlExpression pattern = sql.Constant("TZH:TZM");
            SqlExpression text = sql.Function("TO_CHAR", [timestamp, pattern], true, [true, false], typeof(string));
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
