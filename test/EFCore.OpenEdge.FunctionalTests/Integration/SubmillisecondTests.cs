#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration;

/// <summary>Checks temporal precision in predicates and nullable projections on OpenEdge.</summary>
[Collection("OpenEdge database")]
public sealed class SubmillisecondTests : OpenEdgeTestBase
{
    /// <summary>Tick-backed intervals keep the sign and the final four fractional digits.</summary>
    [Theory]
    [InlineData(1234567L)]
    [InlineData(-1234567L)]
    [InlineData(long.MinValue)]
    [InlineData(long.MaxValue)]
    public async Task FiltersDurationComponentsAsync(long ticks)
    {
        await using DurationContext context = new DurationContext(base.CreateOptionsBuilder<DurationContext>().Options);
        TimeSpan expected = TimeSpan.FromTicks(ticks);
        int microseconds = expected.Microseconds;
        int nanoseconds = expected.Nanoseconds;

        // OpenEdge cannot resolve a parameter in the projection of a derived table.
        // Use a fixed row source and bind the two components in the outer predicate.
        TimeSpan actual = await context.Set<DurationRow>()
            .FromSqlRaw("""
                SELECT CAST('-9223372036854775808' AS BIGINT) AS "Value" FROM SYSPROGRESS.SYSCALCTABLE
                UNION ALL SELECT CAST('9223372036854775807' AS BIGINT) FROM SYSPROGRESS.SYSCALCTABLE
                UNION ALL SELECT CAST(-1234567 AS BIGINT) FROM SYSPROGRESS.SYSCALCTABLE
                UNION ALL SELECT CAST(1234567 AS BIGINT) FROM SYSPROGRESS.SYSCALCTABLE
                """)
            .Where(row => row.Value.Microseconds == microseconds && row.Value.Nanoseconds == nanoseconds)
            .Select(row => row.Value)
            .SingleAsync();

        Assert.Equal(expected, actual);
    }

    /// <summary>Native timestamps retain milliseconds while a missing timestamp still has no components.</summary>
    [Fact]
    public async Task PreservesNullTimestampsAsync()
    {
        await using StorageContext context = new StorageContext(base.CreateOptionsBuilder<StorageContext>().Options);
        int?[] components = await context.Database.SqlQueryRaw<DateTime?>(
                "SELECT CAST(NULL AS TIMESTAMP) AS \"Value\" FROM SYSPROGRESS.SYSCALCTABLE "
                + "UNION ALL SELECT CAST('2025-09-17 12:34:56.987' AS TIMESTAMP) FROM SYSPROGRESS.SYSCALCTABLE")
            .Select(value => (int?)value!.Value.Microsecond + value.Value.Nanosecond)
            .ToArrayAsync();

        Assert.Equal(2, components.Length);
        Assert.Contains(null, components);
        Assert.Contains(0, components);
    }

    private sealed class DurationContext(DbContextOptions<DurationContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<DurationRow>().HasNoKey().Property(row => row.Value).HasConversion<long>();
    }

    private sealed class DurationRow
    {
        public TimeSpan Value { get; init; }
    }
}
