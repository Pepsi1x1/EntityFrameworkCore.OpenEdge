using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks owner correlation when a JSON collection projects a second collection.</summary>
public sealed class OpenEdgeJsonNestedOrdinalTests
{
    /// <summary>Missing parents and empty child collections must each survive the outer projection.</summary>
    [Fact]
    public void PreservesBothArrayPositions()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Record>().AsNoTracking().Select(row => row.Entries
            .Select(entry => entry.Values.Select(item => new { item.Amount, item.Label }).ToList()).ToList())
            .ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Equal(2, sql.Split("LEFT JOIN").Length - 1);
        Assert.Contains("'/Values/'", sql);
        Assert.Contains("'/Amount'", sql);
        Assert.Contains("'/Label'", sql);
        Assert.Contains("IS NOT NULL AND", sql);
        Assert.Contains("COALESCE((", sql);
        Assert.Contains("ORDER BY", sql);
    }

    /// <summary>A nested filter belongs on the child join, preserving parents without matches.</summary>
    [Fact]
    public void KeepsAChildFilterOnTheSecondJoin()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Record>().AsNoTracking().Select(row => row.Entries
            .Select(entry => entry.Values.Where(item => item.Amount != 123).ToList()).ToList())
            .ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        string[] tables = sql.Split("LEFT JOIN");
        Assert.Equal(3, tables.Length);
        Assert.DoesNotContain("'/Amount'", tables[1]);
        Assert.Contains("'/Amount'", tables[2]);
        Assert.Contains("<> 123", tables[2]);
        Assert.DoesNotContain("WHERE", sql);
    }

    private sealed class DocumentContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseOpenEdge("DSN=Offline");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Record>(entity =>
            {
                entity.ToTable("Records", "Support");
                entity.OwnsMany(record => record.Entries, entries =>
                {
                    entries.ToJson();
                    entries.OwnedEntityType.SetContainerColumnType("varchar(4096)");
                    entries.OwnsMany(entry => entry.Values);
                });
            });
        }
    }

    private sealed class Record
    {
        public int Id { get; set; }
        public List<Entry> Entries { get; } = [];
    }

    private sealed class Entry
    {
        public List<Detail> Values { get; } = [];
    }

    private sealed class Detail
    {
        public int Amount { get; set; }
        public string Label { get; set; } = string.Empty;
    }
}
