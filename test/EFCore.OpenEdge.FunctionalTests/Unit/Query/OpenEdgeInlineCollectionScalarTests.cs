#nullable enable

using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks server-side scalar operations on arrays that refer to the current row.</summary>
public sealed class OpenEdgeInlineCollectionScalarTests
{
    /// <summary>The parent value must remain in scope alongside constant and parameter values.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ComparesTheRowAndBoundValues(bool minimum)
    {
        using InlineContext context = new InlineContext();
        int? bound = minimum ? 25 : 35;
        IQueryable<Entry> entries = context.Set<Entry>();
        string sql = minimum
            ? entries.Where(entry => new int?[] { 30, entry.Number, bound }.Min() == 25).ToQueryString()
            : entries.Where(entry => new int?[] { 30, entry.Number, bound }.Max() == 35).ToQueryString();

        Assert.Contains(minimum ? "LEAST(" : "GREATEST(", sql);
        Assert.Contains("\"Number\"", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>A null array element must not erase the non-null candidates.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IgnoresNullCandidates(bool minimum)
    {
        using InlineContext context = new InlineContext();
        int? missing = null;
        IQueryable<Entry> entries = context.Set<Entry>();
        string sql = minimum
            ? entries.Where(entry => new int?[] { 30, entry.Optional, missing }.Min() == 30).ToQueryString()
            : entries.Where(entry => new int?[] { 30, entry.Optional, missing }.Max() == 30).ToQueryString();

        Assert.Contains(minimum ? "LEAST(" : "GREATEST(", sql);
        Assert.Contains("COALESCE(", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>All-null candidates must still produce a null aggregate.</summary>
    [Fact]
    public void RetainsNullWhenAllInputsAreMissing()
    {
        using InlineContext context = new InlineContext();
        string sql = context.Set<Entry>()
            .Where(entry => new[] { entry.Optional, entry.Other }.Min() == null).ToQueryString();

        Assert.Contains(" IS NOT NULL", sql);
        Assert.Contains(" OR ", sql);
        Assert.Contains("LEAST(", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>Both arrays and lists bind the row as the index and as an element.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IndexesTheOriginalValues(bool list)
    {
        using InlineContext context = new InlineContext();
        IQueryable<Entry> entries = context.Set<Entry>();
        string sql = list
            ? entries.Where(entry => new List<int> { 1, entry.Number, 3 }[entry.Number] == 1).ToQueryString()
            : entries.Where(entry => new[] { 1, entry.Number, 3 }[entry.Number] == 1).ToQueryString();

        Assert.Contains("CASE", sql);
        Assert.Contains("\"Number\" = 0", sql);
        Assert.Contains("\"Number\" = 1", sql);
        Assert.Contains("\"Number\" = 2", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>Indexing independent values still uses the ordinary relational lookup.</summary>
    [Fact]
    public void LeavesIndependentValuesAlone()
    {
        using InlineContext context = new InlineContext();
        string sql = context.Set<Entry>().Where(entry => new[] { 1, 2, 3 }[entry.Number] == 1).ToQueryString();

        Assert.Contains("SYSCALCTABLE", sql);
        Assert.Contains("\"_ord\"", sql);
    }

    private sealed class InlineContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);
            optionsBuilder.UseOpenEdge("DSN=Offline");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Entry>().ToTable("Entries", "App");
        }
    }

    private sealed class Entry
    {
        public int Id { get; set; }
        public int Number { get; set; }
        public int? Optional { get; set; }
        public int? Other { get; set; }
    }
}
