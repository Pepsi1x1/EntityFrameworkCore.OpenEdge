using System;
using System.Data.Common;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks opt-in BIGINT tick storage alongside native ODBC TIME columns.</summary>
public sealed class OpenEdgeTimeTicksTests
{
    /// <summary>Equal clock readings are stable when the complete entity key is available.</summary>
    [Fact]
    public void StabilizesTiesWithoutChangingPagingOrExplicitOrder()
    {
        using TimeContext context = new TimeContext();
        IOrderedQueryable<TimeRow> ordered = context.Set<TimeRow>().OrderBy(row => TimeOnly.FromTimeSpan(row.Duration));
        string all = ordered.ToQueryString();
        string page = ordered.Take(5).ToQueryString();
        string explicitOrder = ordered.ThenByDescending(row => row.Id).ToQueryString();
        string scalar = ordered.Select(row => row.Clock).ToQueryString();
        Assert.EndsWith(", \"t\".\"Id\"", all.TrimEnd());
        Assert.DoesNotContain(", \"t\".\"Id\"", page[page.LastIndexOf("ORDER BY", StringComparison.Ordinal)..]);
        Assert.EndsWith(", \"t\".\"Id\" DESC", explicitOrder.TrimEnd());
        Assert.DoesNotContain("\"Id\"", scalar);
    }

    /// <summary>EF's built-in converters retain the final tick and both signed duration extremes.</summary>
    [Theory]
    [InlineData(long.MinValue)]
    [InlineData(long.MaxValue)]
    [InlineData(-1L)]
    [InlineData(0L)]
    public void KeepsAllTicksInTheOptInMappings(long ticks)
    {
        using TimeContext context = new TimeContext();
        IEntityType row = context.Model.FindEntityType(typeof(TimeRow));
        ValueConverter duration = row.FindProperty(nameof(TimeRow.Duration)).GetTypeMapping().Converter;
        ValueConverter clock = row.FindProperty(nameof(TimeRow.Clock)).GetTypeMapping().Converter;
        Assert.IsType<TimeSpanToTicksConverter>(duration);
        Assert.IsType<TimeOnlyToTicksConverter>(clock);
        Assert.Equal(ticks, duration.ConvertToProvider(TimeSpan.FromTicks(ticks)));
        Assert.Equal(TimeSpan.FromTicks(ticks), duration.ConvertFromProvider(ticks));
        Assert.Equal(TimeOnly.MaxValue.Ticks, clock.ConvertToProvider(TimeOnly.MaxValue));
        Assert.Equal(TimeOnly.MaxValue, clock.ConvertFromProvider(TimeOnly.MaxValue.Ticks));
        Assert.Equal("time", row.FindProperty(nameof(TimeRow.Native)).GetColumnType());
    }

    /// <summary>OpenEdge MOD loses low digits on 64-bit operands. Reduction must precede MOD.</summary>
    [Fact]
    public void ReducesLongDurationsBeforeModulo()
    {
        using TimeContext context = new TimeContext();
        string text = context.Set<TimeRow>()
            .Where(row => row.Duration.Milliseconds == 477 && row.Duration.Microseconds == 580
                && row.Duration.Nanoseconds == 700 && row.Duration.Hours == 2)
            .ToQueryString();
        Assert.Contains("LEFT(", text);
        Assert.Contains("RIGHT(", text);
        Assert.Contains("SIGN(", text);
        Assert.DoesNotContain("MOD(CAST(\"t\".\"Duration\" AS bigint)", text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Arithmetic wraps at midnight and binds the comparison in clock ticks.</summary>
    [Fact]
    public void WrapsClockArithmeticAndBindsTickParameters()
    {
        using TimeContext context = new TimeContext();
        TimeOnly target = TimeOnly.MaxValue;
        using DbCommand command = context.Set<TimeRow>()
            .Where(row => row.Clock.AddHours(-1.5) == target)
            .CreateDbCommand();
        Assert.Equal(target.Ticks, command.Parameters[0].Value);
        Assert.Contains("MOD(", command.CommandText);
        Assert.Contains("864000000000", command.CommandText);
        Assert.DoesNotContain("TIMESTAMPADD", command.CommandText);
    }

    /// <summary>The signed tick count is reduced before adding to avoid overflow at either extreme.</summary>
    [Theory]
    [InlineData(long.MaxValue)]
    [InlineData(long.MinValue)]
    public void PreservesFullDurationParameters(long ticks)
    {
        using TimeContext context = new TimeContext();
        TimeSpan interval = TimeSpan.FromTicks(ticks);
        using DbCommand command = context.Set<TimeRow>()
            .Where(row => row.Clock.Add(interval) == row.Clock)
            .CreateDbCommand();
        Assert.NotEmpty(command.Parameters.Cast<DbParameter>());
        Assert.All(command.Parameters.Cast<DbParameter>(), parameter => Assert.Equal(ticks, parameter.Value));
        Assert.Contains("RIGHT(", command.CommandText);
        Assert.Contains("LEFT(", command.CommandText);
        Assert.Contains("86400000", command.CommandText);
    }

    /// <summary>Subtraction returns the positive clock difference with all seven decimal places.</summary>
    [Fact]
    public void SubtractsClockValuesInTicks()
    {
        using TimeContext context = new TimeContext();
        TimeSpan target = TimeSpan.FromTicks(7);
        using DbCommand command = context.Set<TimeRow>()
            .Where(row => row.Clock - new TimeOnly(22, 0) == target)
            .CreateDbCommand();
        Assert.Equal(target.Ticks, command.Parameters[0].Value);
        Assert.Contains("MOD(", command.CommandText);
        Assert.DoesNotContain("TIMESTAMPDIFF", command.CommandText);
    }

    /// <summary>Only mixed clock storage requires matching units before a comparison.</summary>
    [Fact]
    public void ComparesTimestampAndTimeOnlyUsingTheSameUnits()
    {
        using TimeContext context = new TimeContext();
        IQueryable<TimeRow> rows = context.Set<TimeRow>();
        string mixed = rows.Where(row => TimeOnly.FromDateTime(row.Timestamp) == row.Clock).ToQueryString();
        string native = rows.Where(row => row.Native.Hour == 12).ToQueryString();
        Assert.Contains("TIMESTAMPDIFF(SQL_TSI_FRAC_SECOND", mixed);
        Assert.Contains("10000", mixed);
        Assert.Contains("HOUR(", native);
        Assert.DoesNotContain("TIMESTAMPDIFF", native);
    }

    private sealed class TimeContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseOpenEdge("DSN=Offline");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TimeRow>().Property(row => row.Clock).HasConversion<long>();
            modelBuilder.Entity<TimeRow>().Property(row => row.Duration).HasConversion<long>();
        }
    }

    private sealed class TimeRow
    {
        public int Id { get; set; }
        public TimeOnly Clock { get; set; }
        public TimeSpan Duration { get; set; }
        public TimeOnly Native { get; set; }
        public DateTime Timestamp { get; set; }
    }
}
