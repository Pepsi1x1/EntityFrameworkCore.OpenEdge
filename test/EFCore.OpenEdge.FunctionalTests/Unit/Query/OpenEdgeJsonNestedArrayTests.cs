#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies paths through primitive arrays and collections of owned JSON values.</summary>
public sealed class OpenEdgeJsonNestedArrayTests
{
    /// <summary>String membership should decode an element at its full JSON path.</summary>
    [Fact]
    public void SearchesNestedStringArray()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Record>().Where(record => record.Content.Names.Contains("e1")).ToQueryString();

        Assert.Contains("EXISTS", sql);
        Assert.Contains("'#/tags~1list'", sql);
        Assert.Contains("'/tags~1list/'", sql);
        Assert.Contains(" = 'e1'", sql);
    }

    /// <summary>Nested calendar dates retain the typed SQL DATE comparison and the full path.</summary>
    [Fact]
    public void ComparesNestedCalendarDates()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Record>()
            .Where(record => record.Content.Days.Contains(new DateOnly(2023, 1, 1))).ToQueryString();

        Assert.Contains("EXISTS", sql);
        Assert.Contains("'#/Days'", sql);
        Assert.Contains("'/Days/'", sql);
        Assert.Contains(" AS date)", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("{d '2023-01-01'}", sql);
    }

    /// <summary>A direct date lookup needs no auxiliary ordinal rows.</summary>
    [Fact]
    public void IndexesNestedCalendarDates()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Record>()
            .Where(record => record.Content.Days[1] == new DateOnly(2024, 2, 29)).ToQueryString();

        Assert.Contains("'/Days/1'", sql);
        Assert.Contains(" AS date)", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("{d '2024-02-29'}", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>Ordering and filtering both use a direct index when no scan is required.</summary>
    [Fact]
    public void UsesDirectIndexesInPredicatesAndOrdering()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Record>().Where(record => record.Content.Names[1] == "e2")
            .OrderBy(record => record.Content.Numbers[0]).ToQueryString();

        Assert.Contains("'/tags~1list/1'", sql);
        Assert.Contains("'/Numbers/0'", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>The document prefix must be shared by the array length and value.</summary>
    [Fact]
    public void FlattensNestedStringArray()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Record>().SelectMany(record => record.Content.Names).ToQueryString();

        Assert.Contains("INNER JOIN", sql);
        Assert.Contains("'#/tags~1list'", sql);
        Assert.Contains("'/tags~1list/'", sql);
        Assert.DoesNotContain("APPLY", sql);
    }

    /// <summary>Only a local position can be selected inside a correlated scalar subquery.</summary>
    [Fact]
    public void ProjectsTheNestedPropertyOfTheFirstMatch()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Record>().Where(record => record.Content.Items
            .Where(item => item.Quantity > 0).ElementAt(0).Info.Label == "item").ToQueryString();

        Assert.Contains("'/Items/'", sql);
        Assert.Contains("'/Info/Label'", sql);
        Assert.Contains("'/Quantity'", sql);
        Assert.Contains("SELECT \"v\".\"_ord\"", sql);
        Assert.DoesNotContain("SELECT SUBSTRING(", sql);
    }

    /// <summary>Skipping an unfiltered prefix changes the direct index, not the JSON path.</summary>
    [Fact]
    public void ProjectsNestedPropertyAfterSkip()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Record>().Where(record => record.Content.Items
            .Skip(1).ElementAt(0).Info.Label == "item").ToQueryString();

        Assert.Contains("'/Items/1/Info/Label'", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>A page index is relative to the retained array even if the skipped count is negative.</summary>
    [Fact]
    public void CombinesPageAndElementOffsetsWithoutOverflow()
    {
        using DocumentContext context = new DocumentContext();
        IQueryable<Record> records = context.Set<Record>();
        string combined = records.Where(record => record.Content.Items
            .Skip(2).ElementAt(3).Info.Label == "item").ToQueryString();
        string negative = records.Where(record => record.Content.Items
            .Skip(-1).ElementAt(2).Info.Label == "item").ToQueryString();
        string overflow = records.Where(record => record.Content.Items
            .Skip(int.MaxValue).ElementAt(2).Info.Label == "item").ToQueryString();

        Assert.Contains("'/Items/5/Info/Label'", combined);
        Assert.Contains("'/Items/2/Info/Label'", negative);
        Assert.Contains("'/Items/2147483647/Info/Label'", overflow);
    }

    /// <summary>A primitive collection within an owned document uses the containing column's size.</summary>
    [Fact]
    public void CountsNestedElementsWithoutAnOrdinalScan()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Record>().Where(record => record.Content.Names.Length == 2).ToQueryString();

        Assert.Contains("'#/tags~1list'", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>Sorting the original rows is required before locating a field in the selected element.</summary>
    [Fact]
    public void ProjectsNestedPropertyAfterOrderedSkip()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Record>().Where(record => record.Content.Items
            .OrderByDescending(item => item.Quantity).Skip(1).ElementAt(0).Info.Label == "item").ToQueryString();

        Assert.Contains("'/Info/Label'", sql);
        Assert.Contains("SELECT \"v\".\"_ord\"", sql);
        Assert.Contains(" DESC", sql);
        Assert.Contains("OFFSET 1", sql);
    }

    private sealed class DocumentContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);
            optionsBuilder.UseOpenEdge("DSN=Offline");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Record>(entity =>
            {
                entity.ToTable("Records", "Support");
                entity.OwnsOne(record => record.Content, content =>
                {
                    content.ToJson();
                    content.OwnedEntityType.SetContainerColumnType("varchar(4096)");
                    content.PrimitiveCollection(value => value.Names).HasJsonPropertyName("tags/list");
                    content.OwnsMany(value => value.Items, item => item.OwnsOne(entry => entry.Info));
                });
            });
        }
    }

    private sealed class Record
    {
        public int Id { get; set; }
        public required Detail Content { get; set; }
    }

    private sealed class Detail
    {
        public string[] Names { get; set; } = [];
        public DateOnly[] Days { get; init; } = [];
        public int[] Numbers { get; set; } = [];
        public List<Item> Items { get; set; } = [];
    }

    private sealed class Item
    {
        public int Quantity { get; set; }
        public required Description Info { get; set; }
    }

    private sealed class Description
    {
        public required string Label { get; set; }
    }
}
