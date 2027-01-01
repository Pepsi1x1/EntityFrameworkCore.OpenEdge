using System;
using System.Data.Common;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Integration;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies how temporal operators bind intervals and shape their results for ODBC.</summary>
public sealed class OpenEdgeTimestampArithmeticTests
{
    /// <summary>Both interval components must receive the complete signed millisecond count.</summary>
    [Theory]
    [InlineData(1000L)]
    [InlineData(12345678L)]
    [InlineData(35000789100000L)]
    [InlineData(-35000789100000L)]
    public void BindsOffsetArithmeticAsMilliseconds(long ticks)
    {
        using StorageContext context = CreateContext();
        TimeSpan duration = TimeSpan.FromTicks(ticks);
        using DbCommand command = context.Set<StorageRow>()
            .Where(row => row.ZonedValue < DateTimeOffset.Now - duration)
            .Select(row => row.Id)
            .CreateDbCommand();

        Assert.Contains("TIMESTAMPADD(SQL_TSI_DAY", command.CommandText);
        Assert.Contains("TIMESTAMPADD(SQL_TSI_FRAC_SECOND", command.CommandText);
        Assert.Contains("TO_TIMESTAMP_TZ(", command.CommandText);
        Assert.Contains("TZH:TZM", command.CommandText);
        long milliseconds = ticks / TimeSpan.TicksPerMillisecond;
        Assert.Equal(2, command.Parameters.Count);
        Assert.Equal(milliseconds, command.Parameters[0].Value);
        Assert.Equal(milliseconds, command.Parameters[1].Value);
    }

    /// <summary>A captured negative interval must not become a SQL line comment when inlined.</summary>
    [Fact]
    public void ProjectsSubtractionOfNegativeInterval()
    {
        using StorageContext context = CreateContext();
        TimeSpan duration = TimeSpan.FromTicks(-35000789100000L);
        using DbCommand command = context.Set<StorageRow>().Select(row => row.ZonedValue - duration).CreateDbCommand();

        Assert.Contains("TIMESTAMPADD(SQL_TSI_DAY", command.CommandText);
        Assert.DoesNotContain("--", command.CommandText);
    }

    /// <summary>Subtraction and fractional day calculations must both execute in SQL.</summary>
    [Fact]
    public void ProjectsElapsedTimeAndTotalDays()
    {
        using StorageContext context = CreateContext();
        string sql = context.Set<StorageRow>().Select(row => new
        {
            Elapsed = row.TimestampValue - new DateTime(1997, 1, 1),
            Days = (row.TimestampValue - new DateTime(1997, 1, 1)).TotalDays
        }).ToQueryString();

        Assert.Equal(2, sql.Split("TIMESTAMPDIFF(SQL_TSI_FRAC_SECOND", StringSplitOptions.None).Length - 1);
        Assert.Contains("86400000", sql);
    }

    /// <summary>Large signed millisecond offsets are split without losing the remainder.</summary>
    [Theory]
    [InlineData(1000000000000d)]
    [InlineData(-1000000000000d)]
    public void UsesTwoSignedIntervalsForLargeMillisecondOffsets(double milliseconds)
    {
        using StorageContext context = CreateContext();
        using DbCommand command = context.Set<StorageRow>()
            .Where(row => row.TimestampValue.AddMilliseconds(milliseconds) < DateTime.UnixEpoch)
            .CreateDbCommand();

        Assert.Contains("TIMESTAMPADD(SQL_TSI_DAY", command.CommandText);
        Assert.Contains("TIMESTAMPADD(SQL_TSI_FRAC_SECOND", command.CommandText);
        Assert.Equal(2, command.Parameters.Count);
        Assert.Equal(milliseconds, command.Parameters[0].Value);
        Assert.Equal(milliseconds, command.Parameters[1].Value);
    }

    /// <summary>Computed timestamps require explicit conversion on both sides of the comparison.</summary>
    [Fact]
    public void TypesAnOffsetParameterComparedWithLocalMidnight()
    {
        using StorageContext context = CreateContext();
        DateTimeOffset lowerBound = DateTimeOffset.UnixEpoch;
        string sql = context.Set<StorageRow>().Where(row => lowerBound <= row.ZonedValue.Date).ToQueryString();

        Assert.Contains("TO_TIMESTAMP_TZ(?) <= TO_TIMESTAMP_TZ(CAST(", sql);
        Assert.DoesNotContain("AS timestamp with time zone", sql);
    }

    /// <summary>Concatenating several scalar values must not exhaust the driver row buffer.</summary>
    [Fact]
    public void BoundsScalarStringConversionsWithoutNarrowingText()
    {
        using StorageContext context = CreateContext();
        string sql = context.Set<StorageRow>().Select(row => new
        {
            Number = "Value " + row.LargeInteger,
            Date = "Date " + row.ZonedValue,
            row.Label
        }).ToQueryString();

        Assert.Equal(2, sql.Split("AS VARCHAR(128)", StringSplitOptions.None).Length - 1);
        Assert.DoesNotContain("CAST(\"s\".\"Label\"", sql);
    }

    private static StorageContext CreateContext()
    {
        DbContextOptions<StorageContext> options = new DbContextOptionsBuilder<StorageContext>()
            .UseOpenEdge("DSN=Offline")
            .Options;
        return new StorageContext(options);
    }
}
