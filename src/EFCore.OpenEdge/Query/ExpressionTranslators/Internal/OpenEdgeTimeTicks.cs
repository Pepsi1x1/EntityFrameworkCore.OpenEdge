#nullable enable

using System;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal;

/// <summary>Composes exact arithmetic for clock and interval properties explicitly mapped to BIGINT ticks.</summary>
internal sealed class OpenEdgeTimeTicks(ISqlExpressionFactory sql)
{
    private static readonly RelationalTypeMapping Clock = (RelationalTypeMapping)new LongTypeMapping("bigint")
        .WithComposedConverter(TimeOnlyToTicksConverter.Instance);
    private static readonly RelationalTypeMapping Duration = (RelationalTypeMapping)new LongTypeMapping("bigint")
        .WithComposedConverter(TimeSpanToTicksConverter.Instance);

    internal static bool IsClock(SqlExpression value) => value.TypeMapping?.Converter is TimeOnlyToTicksConverter;

    internal static bool IsDuration(SqlExpression value) => value.TypeMapping?.Converter is TimeSpanToTicksConverter;

    internal SqlExpression ToClock(SqlExpression value) => sql.Convert(value, typeof(TimeOnly), Clock);

    internal SqlExpression ToDuration(SqlExpression value) => sql.Convert(value, typeof(TimeSpan), Duration);

    internal SqlExpression Read(SqlExpression value)
    {
        if (value is SqlConstantExpression constant)
        {
            if (constant.Value is TimeOnly time)
            {
                return sql.Constant(time.Ticks);
            }

            if (constant.Value is TimeSpan interval)
            {
                return sql.Constant(interval.Ticks);
            }
        }

        if (value is SqlParameterExpression parameter)
        {
            value = parameter.ApplyTypeMapping(value.Type == typeof(TimeOnly) ? Clock : Duration);
        }

        if (IsClock(value) || IsDuration(value))
        {
            return sql.Convert(value, typeof(long));
        }

        // Converting a timestamp to TIME first would lose its fractional second.
        if (value is SqlUnaryExpression { OperatorType: ExpressionType.Convert, Operand: var timestamp }
            && timestamp.Type == typeof(DateTime))
        {
            value = timestamp;
        }

        OpenEdgeTimestampExpressions clock = new OpenEdgeTimestampExpressions(sql);
        SqlExpression milliseconds = OpenEdgeTimestampExpressions.IsMillisecondDuration(value)
            ? sql.Convert(value, typeof(long))
            : clock.Milliseconds(value);
        return sql.Multiply(milliseconds, sql.Constant(TimeSpan.TicksPerMillisecond));
    }

    internal SqlExpression Subtract(SqlExpression end, SqlExpression start)
    {
        SqlExpression difference = sql.Subtract(this.Read(end), this.Read(start));
        return this.ToDuration(this.Wrap(difference));
    }

    internal SqlExpression Add(SqlExpression time, SqlExpression interval)
    {
        SqlExpression delta;
        if (interval is SqlConstantExpression { Value: TimeSpan span })
        {
            delta = sql.Constant(span.Ticks % TimeSpan.TicksPerDay);
        }
        else
        {
            // Reduce the interval before adding, including for TimeSpan.MinValue.
            delta = this.WithinDay(this.Read(interval));
        }

        return this.ToClock(this.Wrap(sql.Add(this.Read(time), delta)));
    }

    internal SqlExpression AddUnits(SqlExpression time, SqlExpression amount, long ticksPerUnit)
    {
        SqlExpression delta;
        if (amount is SqlConstantExpression { Value: double value })
        {
            TimeOnly shifted = ticksPerUnit == TimeSpan.TicksPerHour
                ? TimeOnly.MinValue.AddHours(value)
                : TimeOnly.MinValue.AddMinutes(value);
            delta = sql.Constant(shifted.Ticks);
        }
        else
        {
            // TimeOnly truncates to signed ticks before reducing modulo a day.
            SqlExpression scaled = sql.Multiply(amount, sql.Constant((double)ticksPerUnit));
            delta = this.WithinDay(sql.Convert(scaled, typeof(long)));
        }

        return this.ToClock(this.Wrap(sql.Add(this.Read(time), delta)));
    }

    internal SqlExpression WholeMilliseconds(SqlExpression ticks)
    {
        // BIGINT MOD is implemented through floating point. Strip the last four
        // decimal digits before arithmetic so the largest magnitude fits in 53 bits.
        SqlExpression text = sql.Convert(ticks, typeof(string));
        SqlExpression length = sql.Function("LENGTH", [text], true, [true], typeof(int));
        SqlExpression count = sql.Subtract(length, sql.Constant(4));
        SqlExpression prefix = sql.Function("LEFT", [text, count], true, [true, true], typeof(string));
        SqlExpression positive = sql.GreaterThanOrEqual(ticks, sql.Constant(TimeSpan.TicksPerMillisecond));
        SqlExpression negative = sql.LessThanOrEqual(ticks, sql.Constant(-TimeSpan.TicksPerMillisecond));
        SqlExpression zero = sql.Convert(sql.Constant(0), typeof(long));
        CaseWhenClause full = new CaseWhenClause(sql.OrElse(positive, negative), sql.Convert(prefix, typeof(long)));
        return sql.Case([full, new CaseWhenClause(sql.IsNotNull(ticks), zero)], null);
    }

    internal SqlExpression SignedSuffix(SqlExpression ticks, int places)
    {
        // Take ABS on the suffix only. ABS(long.MinValue) would overflow.
        SqlExpression text = sql.Convert(ticks, typeof(string));
        SqlExpression suffix = sql.Function("RIGHT", [text, sql.Constant(places)], true, [true, false], typeof(string));
        SqlExpression digits = sql.Convert(suffix, typeof(int));
        SqlExpression magnitude = sql.Function("ABS", [digits], true, [true], typeof(int));
        SqlExpression sign = sql.Function("SIGN", [ticks], true, [true], typeof(int));
        return sql.Multiply(sign, magnitude);
    }

    private SqlExpression WithinDay(SqlExpression ticks)
    {
        SqlExpression milliseconds = this.WholeMilliseconds(ticks);
        SqlExpression remainder = sql.Modulo(milliseconds, sql.Constant(TimeSpan.MillisecondsPerDay));
        SqlExpression whole = sql.Multiply(remainder, sql.Constant(TimeSpan.TicksPerMillisecond));
        SqlExpression suffix = sql.Convert(this.SignedSuffix(ticks, 4), typeof(long));
        return sql.Add(whole, suffix);
    }

    private SqlExpression Wrap(SqlExpression ticks)
    {
        SqlExpression day = sql.Constant(TimeSpan.TicksPerDay);
        return sql.Modulo(sql.Add(ticks, day), day);
    }
}
