#nullable enable

using System;
using EntityFrameworkCore.OpenEdge.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage;

/// <summary>Verifies exact UTC and offset storage independently of the ODBC connection.</summary>
public sealed class OpenEdgeDateTimeOffsetConverterTests
{
    /// <summary>Extreme UTC clocks, quarter-hour zones and maximum offsets keep their original local readings.</summary>
    [Theory]
    [InlineData(0L, 0)]
    [InlineData(3155378975999999999L, 0)]
    [InlineData(638511999999999999L, -840)]
    [InlineData(638511999999999999L, 840)]
    [InlineData(638511999999999999L, -45)]
    public void RoundTripsAllSevenDigits(long ticks, int minutes)
    {
        DateTimeOffset value = new DateTimeOffset(ticks, TimeSpan.FromMinutes(minutes));
        string encoded = OpenEdgeDateTimeOffsetConverter.Format(value);

        Assert.Equal(32, encoded.Length);
        Assert.True(value.EqualsExact(OpenEdgeDateTimeOffsetConverter.Parse(encoded)));
    }

    /// <summary>Damaged storage must not silently yield a different local time.</summary>
    [Theory]
    [InlineData("2024-01-01 15:11:04:1234567Z+841")]
    [InlineData("2024-01-01 15:11:04:1234567Z1045")]
    [InlineData("2024-01-01 15:11:04:1234567-0090")]
    [InlineData("2024-01-01 15:11:04:123Z+000")]
    [InlineData("2024-02-30 15:11:04:1234567Z+000")]
    public void RejectsMalformedStorage(string text)
        => Assert.Throws<FormatException>(() => OpenEdgeDateTimeOffsetConverter.Parse(text));
}
