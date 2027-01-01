#nullable enable

using System;
using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EntityFrameworkCore.OpenEdge.Storage;

/// <summary>
/// Stores a DateTimeOffset in 32 characters, preserving its UTC ticks and original offset.
/// Configure with <c>HasConversion&lt;OpenEdgeDateTimeOffsetConverter&gt;()</c> on a text column.
/// </summary>
public sealed class OpenEdgeDateTimeOffsetConverter : ValueConverter<DateTimeOffset, string>
{
    internal const int UTC_LENGTH = 27;
    internal const int OFFSET_LENGTH = 4;
    internal const int SIZE = UTC_LENGTH + 1 + OFFSET_LENGTH;
    private const string UTC_FORMAT = "yyyy-MM-dd HH:mm:ss:fffffff";

    /// <summary>Uses a sortable UTC clock followed by Z and the signed offset in minutes.</summary>
    public OpenEdgeDateTimeOffsetConverter()
        : base(value => Format(value), text => Parse(text), new ConverterMappingHints(size: SIZE))
    {
    }

    /// <summary>Formats an instant without rounding it to native OpenEdge timestamp precision.</summary>
    public static string Format(DateTimeOffset value)
    {
        string utc = value.UtcDateTime.ToString(UTC_FORMAT, CultureInfo.InvariantCulture);
        int minutes = (int)value.Offset.TotalMinutes;
        return utc + "Z" + minutes.ToString("+000;-000;+000", CultureInfo.InvariantCulture);
    }

    /// <summary>Restores both the instant and the original local clock from the stored representation.</summary>
    public static DateTimeOffset Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length != SIZE || text[UTC_LENGTH] != 'Z' || text[^OFFSET_LENGTH] is not ('+' or '-')
            || !int.TryParse(text.AsSpan(SIZE - OFFSET_LENGTH), NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out int minutes)
            || minutes is < -840 or > 840)
        {
            throw new FormatException("Invalid OpenEdge UTC timestamp or offset.");
        }

        DateTime utc = DateTime.ParseExact(text.AsSpan(0, UTC_LENGTH), UTC_FORMAT,
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
        return new DateTimeOffset(utc).ToOffset(TimeSpan.FromMinutes(minutes));
    }
}
