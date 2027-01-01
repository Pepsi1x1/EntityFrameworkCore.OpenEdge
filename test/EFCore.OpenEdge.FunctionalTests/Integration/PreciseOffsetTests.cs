#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration;

/// <summary>Verifies both local clock preservation and UTC comparison semantics at tick precision.</summary>
[Collection("OpenEdge database")]
public sealed class PreciseOffsetTests : OpenEdgeTestBase
{
    /// <summary>A one-tick change is distinct and a different offset at the same instant is equal.</summary>
    [Fact]
    public async Task ComparesUtcInstantsAndReadsLocalComponentsAsync()
    {
        await using ClockContext context = new ClockContext(base.CreateOptionsBuilder<ClockContext>().Options);
        IRelationalDatabaseCreator creator = context.GetService<IRelationalDatabaseCreator>();
        await creator.CreateTablesAsync();
        try
        {
            DateTimeOffset first = new DateTimeOffset(2025, 1, 1, 0, 15, 0, TimeSpan.FromMinutes(345)).AddTicks(1234567);
            DateTimeOffset second = first.ToOffset(TimeSpan.FromMinutes(-210));
            DateTimeOffset next = first.AddTicks(1);
            context.AddRange(new Reading(1, first), new Reading(2, second), new Reading(3, next));
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            IQueryable<Reading> readings = context.Set<Reading>().OrderBy(row => row.Id);
            Reading[] stored = await readings.ToArrayAsync();
            Assert.True(first.EqualsExact(stored[0].Stamp));
            Assert.True(second.EqualsExact(stored[1].Stamp));
            Assert.True(next.EqualsExact(stored[2].Stamp));
            TimeSpan[] times = await readings.Select(row => row.Stamp.TimeOfDay).ToArrayAsync();
            TimeSpan[] offsets = await readings.Select(row => row.Stamp.Offset).ToArrayAsync();
            Assert.Equal([first.TimeOfDay, second.TimeOfDay, next.TimeOfDay], times);
            Assert.Equal([first.Offset, second.Offset, next.Offset], offsets);

            DateTimeOffset lookup = first.ToUniversalTime();
            IQueryable<int> matching = readings.Where(row => row.Stamp == lookup).Select(row => row.Id);
            int[] equalIds = await matching.ToArrayAsync();
            Assert.Equal([1, 2], equalIds);
            lookup = next;
            Assert.Equal(3, await matching.SingleAsync());
            Assert.Equal(2, await readings.CountAsync(row => row.Stamp < lookup));
            DateTimeOffset[] set = [first.ToUniversalTime(), next.AddDays(1)];
            int[] included = await readings.Where(row => set.Contains(row.Stamp)).Select(row => row.Id).ToArrayAsync();
            Assert.Equal([1, 2], included);
            Assert.Equal(2, await readings.Where(row => row.Stamp.Date == second.Date).Select(row => row.Id).SingleAsync());
            Assert.Equal(3, await readings.Where(row => row.Stamp.Microsecond == 456 && row.Stamp.Nanosecond == 800)
                .Select(row => row.Id).SingleAsync());
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.OFFSET_PRECISION_TEST");
        }
    }

    private sealed record Reading(int Id, DateTimeOffset Stamp);

    private sealed class ClockContext(DbContextOptions<ClockContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Reading>(entity =>
            {
                entity.ToTable("OFFSET_PRECISION_TEST");
                entity.Property(row => row.Id).ValueGeneratedNever();
                entity.Property(row => row.Stamp).HasConversion<OpenEdgeDateTimeOffsetConverter>();
            });
        }
    }
}
