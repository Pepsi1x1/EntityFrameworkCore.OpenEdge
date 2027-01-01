using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks aggregate inputs with nested child projections and optional rows.</summary>
public sealed class OpenEdgeGuardedAggregateTests
{
    /// <summary>Both sides of the condition refer to exactly the same child set.</summary>
    [Fact]
    public void UsesTheFallbackOnlyForMissingChildren()
    {
        using AggregateContext context = CreateContext();
        string sql = context.Set<Child>().Select(row => context.Set<Parent>().Sum(parent =>
            parent.Children.Any() ? parent.Children.FirstOrDefault()!.Id : -1)).ToQueryString();

        Assert.DoesNotContain("EXISTS", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("MIN(", sql);
        Assert.Contains("GROUP BY", sql);
        Assert.Contains("SUM(COALESCE(\"oe_totals\".\"oe_value\", -1))", sql);
    }

    /// <summary>Different child filters cannot share a single empty-set test.</summary>
    [Fact]
    public void LeavesIndependentPresenceConditionIntact()
    {
        using AggregateContext context = CreateContext();
        string sql = context.Set<Child>().Select(row => context.Set<Parent>().Sum(parent =>
            parent.Children.Any(child => child.Id > 7) ? parent.Children.FirstOrDefault()!.Id : -1)).ToQueryString();

        Assert.Contains("EXISTS", sql);
        Assert.Contains("\"Id\" > 7", sql);
        Assert.DoesNotContain("oe_totals", sql);
    }

    /// <summary>A present child can have a null code. MIN or COALESCE would change that result.</summary>
    [Fact]
    public void PreservesNullWhenTheFirstChildExists()
    {
        using AggregateContext context = CreateContext();
        string sql = context.Set<Child>().Select(row => context.Set<Parent>().Sum(parent =>
            parent.Children.Any()
                ? parent.Children.OrderBy(child => child.Code).FirstOrDefault()!.Code
                : -1)).ToQueryString();

        Assert.Contains("EXISTS", sql);
        Assert.Contains("\"Code\"", sql);
        Assert.DoesNotContain("MIN(", sql);
        Assert.DoesNotContain("oe_totals", sql);
    }

    /// <summary>Group by both parts of the child key before computing the per-parent sum.</summary>
    [Fact]
    public void ProjectsSumOfChildMaxima()
    {
        using AggregateContext context = CreateContext();
        string sql = context.Set<Parent>().Select(parent => parent.Children
            .Select(child => child.Entries.Select(entry => entry.Amount).Max()).Sum()).ToQueryString();

        Assert.DoesNotContain("SUM((", sql);
        Assert.Contains("MAX(", sql);
        Assert.Equal(2, sql.Split("LEFT JOIN").Length - 1);
        Assert.Matches("GROUP BY \"\\w+\"[.]\"ParentId\", \"\\w+\"[.]\"ChildId\"", sql);
        Assert.Matches("COALESCE\\(.*\"oe_value\".*0\\)", sql);
    }

    /// <summary>Each occurrence of an entry in overlapping branches contributes to the sum.</summary>
    [Fact]
    public void PreservesBothBranchesBeforeSumming()
    {
        using AggregateContext context = CreateContext();
        string sql = context.Set<Parent>().Select(parent => parent.Children.Where(child => child.Code == 3)
            .Concat(parent.Children.Where(child => child.Id > 7))
            .Select(child => child.Entries.Select(entry => entry.Amount).Sum()).Sum()).ToQueryString();

        Assert.Contains("\"Code\" = 3", sql);
        Assert.Contains("\"Id\" > 7", sql);
        Assert.Matches("(?s)UNION ALL.*LEFT JOIN .*GROUP BY .*\"ChildId\".*GROUP BY .*\"ParentId\"", sql);
        Assert.Equal(2, sql.Split("LEFT JOIN").Length - 1);
    }

    /// <summary>Parents without matching children must compare against zero.</summary>
    [Fact]
    public void PreservesEmptySumsWhenFilteringParents()
    {
        using AggregateContext context = CreateContext();
        string sql = context.Set<Parent>()
            .Where(parent => parent.Id > parent.Children.Where(child => child.Id > 2).Sum(child => child.Id))
            .ToQueryString();

        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("\"Id\" > 2", sql);
        Assert.Contains("GROUP BY", sql);
        Assert.Contains("\"Id\" > COALESCE(\"oe_totals\".\"oe_value\", 0)", sql);
    }

    /// <summary>Sort by an optional child's entries without losing a parent or the secondary ordering.</summary>
    [Fact]
    public void OrdersByAnOptionalRowsCount()
    {
        using AggregateContext context = CreateContext();
        string sql = (from parent in context.Set<Parent>()
                      from child in parent.Children.DefaultIfEmpty()
                      orderby child.Entries.Count, child.Id descending
                      select parent.Id).ToQueryString();

        Assert.Equal(2, sql.Split("LEFT JOIN").Length - 1);
        Assert.Contains("COUNT(*)", sql);
        Assert.Contains("\"oe_totals\".\"oe_value\"", sql);
        Assert.Matches("ORDER BY 2, .*\"Id\" DESC, \"\\w+\"[.]\"Id\"$", sql);
    }

    private static AggregateContext CreateContext()
    {
        DbContextOptions<AggregateContext> options = new DbContextOptionsBuilder<AggregateContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new AggregateContext(options);
    }

    private sealed class AggregateContext(DbContextOptions<AggregateContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Parent>().HasMany(parent => parent.Children)
                .WithOne().HasForeignKey(child => child.ParentId);
            modelBuilder.Entity<Child>().HasMany(child => child.Entries).WithOne()
                .HasPrincipalKey(child => new { child.ParentId, child.Id })
                .HasForeignKey(entry => new { entry.ParentId, entry.ChildId });
        }
    }

    private sealed class Parent
    {
        public int Id { get; set; }
        public List<Child> Children { get; set; } = [];
    }

    private sealed class Child
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
        public int? Code { get; set; }
        public List<Entry> Entries { get; set; } = [];
    }

    private sealed class Entry
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
        public int ChildId { get; set; }
        public int Amount { get; set; }
    }
}
