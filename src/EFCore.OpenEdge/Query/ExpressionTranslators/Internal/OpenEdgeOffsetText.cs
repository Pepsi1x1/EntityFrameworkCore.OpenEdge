#nullable enable

using System;
using System.Data;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal;

/// <summary>Reads the UTC, offset and fractional fields of an opt-in tick-precision timestamp.</summary>
internal static class OpenEdgeOffsetText
{
    private const int MILLISECOND_LENGTH = 23;
    private static readonly StringTypeMapping NativeClock = new StringTypeMapping(
        "varchar(23)", DbType.AnsiString, size: MILLISECOND_LENGTH);

    internal static bool IsMapped(SqlExpression value)
        => value.TypeMapping?.Converter is OpenEdgeDateTimeOffsetConverter;

    internal static SqlExpression? Component(SqlExpression value, string member, ISqlExpressionFactory sql)
    {
        if (member == nameof(DateTimeOffset.Offset))
        {
            SqlExpression minutes = sql.Convert(OffsetMinutes(value, sql), typeof(long));
            SqlExpression ticks = sql.Multiply(minutes, sql.Constant(TimeSpan.TicksPerMinute));
            return new OpenEdgeTimeTicks(sql).ToDuration(ticks);
        }

        if (member == nameof(DateTimeOffset.TimeOfDay))
        {
            // Add the four remaining tick digits after shifting the UTC clock to
            // local time. The native clock handles midnight and date boundaries.
            SqlExpression milliseconds = new OpenEdgeTimestampExpressions(sql).Milliseconds(Local(value, sql));
            SqlExpression whole = sql.Multiply(milliseconds, sql.Constant(TimeSpan.TicksPerMillisecond));
            SqlExpression extra = sql.Function("SUBSTRING", [value, sql.Constant(MILLISECOND_LENGTH + 1), sql.Constant(4)],
                true, [true, false, false], typeof(string));
            SqlExpression ticks = sql.Add(whole, sql.Convert(extra, typeof(long)));
            return new OpenEdgeTimeTicks(sql).ToDuration(ticks);
        }

        if (member is not (nameof(DateTimeOffset.Microsecond) or nameof(DateTimeOffset.Nanosecond)))
        {
            return null;
        }

        bool nanos = member == nameof(DateTimeOffset.Nanosecond);
        SqlExpression start = sql.Constant(nanos ? OpenEdgeDateTimeOffsetConverter.UTC_LENGTH : MILLISECOND_LENGTH + 1);
        SqlExpression length = sql.Constant(nanos ? 1 : 3);
        SqlExpression fraction = sql.Function("SUBSTRING", [value, start, length], true, [true, false, false], typeof(string));
        SqlExpression digits = sql.Convert(fraction, typeof(int));
        return nanos ? sql.Multiply(digits, sql.Constant((int)TimeSpan.NanosecondsPerTick)) : digits;
    }

    internal static SqlExpression OffsetMinutes(SqlExpression value, ISqlExpressionFactory sql)
    {
        SqlExpression length = sql.Constant(OpenEdgeDateTimeOffsetConverter.OFFSET_LENGTH);
        SqlExpression suffix = sql.Function("RIGHT", [value, length], true, [true, false], typeof(string));
        return sql.Convert(suffix, typeof(int));
    }

    internal static SqlExpression Utc(SqlExpression value, ISqlExpressionFactory sql)
        => sql.Convert(Prefix(value, MILLISECOND_LENGTH, sql), typeof(DateTime));

    internal static SqlExpression Local(SqlExpression value, ISqlExpressionFactory sql)
    {
        OpenEdgeTimestampExpressions clock = new OpenEdgeTimestampExpressions(sql);
        return clock.AddMinutes(Utc(value, sql), OffsetMinutes(value, sql));
    }

    internal static SqlExpression Instant(SqlExpression value, ISqlExpressionFactory sql)
    {
        // DateTimeOffset compares UTC ticks, regardless of how a writer displayed the clock.
        if (IsMapped(value))
        {
            return Prefix(value, OpenEdgeDateTimeOffsetConverter.UTC_LENGTH, sql);
        }

        // A native OpenEdge timestamp cast uses yyyy-MM-dd HH:mm:ss:fff.
        // Pad the four remaining tick digits before comparing it to precise text.
        OpenEdgeTimestampExpressions clock = new OpenEdgeTimestampExpressions(sql);
        SqlExpression native = sql.Convert(clock.Utc(value), typeof(string), NativeClock);
        return sql.Add(native, sql.Constant("0000"));
    }

    private static SqlExpression Prefix(SqlExpression value, int count, ISqlExpressionFactory sql)
        => sql.Function("LEFT", [value, sql.Constant(count)], true, [true, false], typeof(string));
}
