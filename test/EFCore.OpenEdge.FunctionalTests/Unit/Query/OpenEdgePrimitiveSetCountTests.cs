#nullable enable

using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks the SQL used to count sets combining a mapped integer array and independent values.</summary>
public sealed class OpenEdgePrimitiveSetCountTests
{
    /// <summary>A union counts each value once across both inputs.</summary>
    [Fact]
    public void CountsDistinctValuesAndUnmatchedArrayPositions()
    {
        using SetContext context = new SetContext();
        int[] values = [11, 11, 111];
        string sql = context.Set<Sample>().Where(row => row.Readings.Union(values).Count() == 2).ToQueryString();

        Assert.Contains("GROUP BY", sql);
        Assert.DoesNotContain("COUNT(DISTINCT", sql);
        Assert.Contains(" NOT IN (11, 11, 111)", sql);
        Assert.DoesNotContain("?", sql);
        Assert.Contains("LOCATE(", sql);
        Assert.Contains(" + ", sql);
    }

    /// <summary>Runtime values embedded in projections must not be reused by a later execution.</summary>
    [Fact]
    public void RebindsValuesForEveryExecution()
    {
        using SetContext context = new SetContext();
        int[] values = [10, 11];
        IQueryable<Sample> query = context.Set<Sample>().Where(row => row.Readings.Union(values).Count() == 2);
        string before = query.ToQueryString();
        values = [20, 22];
        string after = query.ToQueryString();

        Assert.Contains(" NOT IN (10, 11)", before);
        Assert.Contains(" NOT IN (20, 22)", after);
        Assert.DoesNotContain(" NOT IN (10, 11)", after);
    }

    /// <summary>A predicate on the element still applies before counting the union.</summary>
    [Fact]
    public void CountsFilteredUnion()
    {
        using SetContext context = new SetContext();
        string sql = context.Set<Sample>()
            .Where(row => row.Readings.Where(value => value > 100).Union(new[] { 50 }).Count() == 2).ToQueryString();

        Assert.Contains("GROUP BY", sql);
        Assert.DoesNotContain("COUNT(DISTINCT", sql);
        Assert.Contains(" > 100", sql);
        Assert.Contains("LOCATE(", sql);
    }

    /// <summary>Duplicate array positions must not inflate the intersection.</summary>
    [Fact]
    public void CountsIntersectingValues()
    {
        using SetContext context = new SetContext();
        string sql = context.Set<Sample>()
            .Where(row => row.Readings.Intersect(new[] { 11, 111 }).Count() == 2).ToQueryString();

        Assert.Contains(" IN (11, 111)", sql);
        Assert.Contains("LOCATE(", sql);
        Assert.DoesNotContain("INTERSECT", sql);
    }

    /// <summary>The predicate following a difference belongs on both inputs to the subtraction.</summary>
    [Fact]
    public void CountsOnlyMatchingValuesInTheDifference()
    {
        using SetContext context = new SetContext();
        string sql = context.Set<Sample>()
            .Where(row => new[] { 11, 111 }.Except(row.Readings).Count(value => value % 2 == 1) == 2).ToQueryString();

        Assert.Contains("GROUP BY", sql);
        Assert.DoesNotContain("COUNT(DISTINCT", sql);
        Assert.Contains("LOCATE(", sql);
        Assert.Equal(2, sql.Split("MOD(").Length - 1);
        Assert.DoesNotContain("oe_side", sql);
    }

    /// <summary>Concatenation counts duplicate rows from both sides without deduplicating them.</summary>
    [Fact]
    public void CountsEveryConcatenatedRow()
    {
        using SetContext context = new SetContext();
        int[] values = [11, 11, 111];
        string sql = context.Set<Sample>().Where(row => values.Concat(row.Readings).Count() == 2).ToQueryString();

        Assert.Contains("COUNT(*)", sql);
        Assert.Contains("'#'", sql);
        Assert.Contains(" + ", sql);
        Assert.DoesNotContain("DISTINCT", sql);
        Assert.DoesNotContain("\"_ord\"", sql);
        Assert.DoesNotContain("LOCATE(", sql);
    }

    /// <summary>Nullable elements cannot be counted by COUNT(DISTINCT) or plain IN.</summary>
    [Fact]
    public void KeepsNullSetSemantics()
    {
        using SetContext context = new SetContext();
        string sql = context.Set<Sample>()
            .Where(row => row.Optional.Union(new int?[] { null, 11 }).Count() == 2).ToQueryString();

        Assert.Contains("UNION", sql);
        Assert.DoesNotContain("LOCATE(", sql);
    }

    /// <summary>Joining counts every matching pair, even when the value list has duplicates.</summary>
    [Fact]
    public void PreservesRepeatedMatchesAgainstValues()
    {
        using SetContext context = new SetContext();
        int[] values = [11, 11, 111];
        string sql = context.Set<Sample>().Where(row =>
            row.Readings.Join(values, value => value, item => item, (value, item) => value).Count() == 2).ToQueryString();

        Assert.Contains("CROSS JOIN", sql);
        Assert.Contains("EF_JSON_TOKEN", sql);
        Assert.DoesNotContain("INNER JOIN", sql);
        Assert.DoesNotContain("DISTINCT", sql);
    }

    /// <summary>Joining a projected array must not reference its owner in a derived SELECT.</summary>
    [Fact]
    public void JoinsTheProjectedArrayAsTheSecondInput()
    {
        using SetContext context = new SetContext();
        string sql = context.Set<Sample>().Where(row =>
            new[] { 11, 111 }.Join(row.Readings, item => item, value => value, (item, value) => item).Count() == 2).ToQueryString();

        Assert.Contains("CROSS JOIN", sql);
        Assert.Contains("EF_JSON_TOKEN", sql);
        Assert.DoesNotContain("INNER JOIN", sql);
        Assert.DoesNotContain("DISTINCT", sql);
    }

    private sealed class SetContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);
            optionsBuilder.UseOpenEdge("DSN=Offline");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Sample>(entity =>
            {
                entity.ToTable("Samples", "App");
                entity.PrimitiveCollection(row => row.Readings).HasMaxLength(4096);
                entity.PrimitiveCollection(row => row.Optional).HasMaxLength(4096);
            });
        }
    }

    private sealed class Sample
    {
        public int Id { get; set; }
        public int[] Readings { get; set; } = [];
        public int?[] Optional { get; set; } = [];
    }
}
