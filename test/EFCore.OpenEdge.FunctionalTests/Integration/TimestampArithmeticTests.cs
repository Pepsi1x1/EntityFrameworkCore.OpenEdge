using System;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration;

/// <summary>Exercises temporal operators on the server without creating test tables.</summary>
[Collection("OpenEdge database")]
public sealed class TimestampArithmeticTests : OpenEdgeTestBase
{
    private sealed record DurationProjection(TimeSpan Elapsed, TimeSpan Reverse, double Days);

    /// <summary>A duration may exceed Int32 milliseconds and must retain the original fractional-hour offset.</summary>
    [Theory]
    [InlineData(1000L)]
    [InlineData(12345678L)]
    [InlineData(35000789100000L)]
    [InlineData(-35000789100000L)]
    public async Task PreservesOffsetAcrossDateBoundariesAsync(long ticks)
    {
        await using StorageContext context = new StorageContext(base.CreateOptionsBuilder<StorageContext>().Options);
        TimeSpan duration = TimeSpan.FromTicks(ticks);
        DateTimeOffset timestamp = new DateTimeOffset(2024, 3, 1, 0, 0, 0, 125, TimeSpan.FromMinutes(-210));
        DateTimeOffset result = await context.Database.SqlQueryRaw<DateTimeOffset>(
                "SELECT TO_TIMESTAMP_TZ('2024-03-01 00:00:00.125-03:30') AS \"Value\" FROM SYSPROGRESS.SYSCALCTABLE")
            .Select(value => value - duration)
            .SingleAsync();

        DateTimeOffset expected = timestamp - TimeSpan.FromMilliseconds(ticks / TimeSpan.TicksPerMillisecond);
        Assert.Equal(expected, result);
        Assert.Equal(expected.Offset, result.Offset);
    }

    /// <summary>TimeSpan projections retain the sign, days and milliseconds over a multiyear interval.</summary>
    [Fact]
    public async Task ProjectsLongDurationsAsync()
    {
        await using StorageContext context = new StorageContext(base.CreateOptionsBuilder<StorageContext>().Options);
        DurationProjection result = await context.Database.SqlQueryRaw<DateTime>(
                "SELECT CAST('2024-02-29 13:14:15.678' AS TIMESTAMP) AS \"Value\" FROM SYSPROGRESS.SYSCALCTABLE")
            .Select(value => new DurationProjection(
                value - new DateTime(1997, 1, 1),
                new DateTime(1997, 1, 1) - value,
                (value - new DateTime(1997, 1, 1)).TotalDays))
            .SingleAsync();

        TimeSpan expected = new DateTime(2024, 2, 29, 13, 14, 15, 678) - new DateTime(1997, 1, 1);
        Assert.Equal(expected, result.Elapsed);
        Assert.Equal(-expected, result.Reverse);
        Assert.Equal(expected.TotalDays, result.Days, precision: 9);
    }
}
