#nullable enable

using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies paths projected through a page and a DISTINCT result.</summary>
public sealed class OpenEdgeJsonDistinctPageTests
{
    /// <summary>When the owner key survives, a path can be read from the original document after paging.</summary>
    [Fact]
    public void ReadsAnEscapedPathThroughAKeyedPage()
    {
        using ArchiveContext context = new ArchiveContext();
        string sql = context.Set<Ticket>().OrderBy(ticket => ticket.Id).Select(ticket => ticket.Details.Shipping)
            .Take(10).Distinct().Select(address => address.City).ToQueryString();

        Assert.Contains("'/address~1ship/City'", sql);
        Assert.Contains("FETCH FIRST 10 ROWS ONLY", sql);
        Assert.Contains("SELECT DISTINCT", sql);
        Assert.Equal(1, sql.Split("EF_JSON_TOKEN").Length - 1);
    }

    /// <summary>A second page wider than the first cannot discard any rows before DISTINCT.</summary>
    [Fact]
    public void ReadsANestedDocumentThroughTwoKeyedPages()
    {
        using ArchiveContext context = new ArchiveContext();
        string sql = context.Set<Ticket>().AsNoTracking().OrderBy(ticket => ticket.Id)
            .Select(ticket => ticket.Details).Take(4).Distinct()
            .OrderBy(details => details.Label).Select(details => details.Shipping).Take(8).Distinct()
            .Select(address => address.Lines).ToQueryString();

        Assert.Contains("'/address~1ship/Lines'", sql);
        Assert.Contains("FETCH FIRST 4 ROWS ONLY", sql);
        Assert.DoesNotContain("FETCH FIRST 8 ROWS ONLY", sql);
        Assert.DoesNotContain("'/Label'", sql);
        Assert.Equal(1, sql.Split("EF_JSON_TOKEN").Length - 1);
    }

    /// <summary>A narrower second page still needs its requested sort and limit.</summary>
    [Fact]
    public void RetainsASecondPageWhichCanEliminateRows()
    {
        using ArchiveContext context = new ArchiveContext();
        string sql = context.Set<Ticket>().AsNoTracking().OrderBy(ticket => ticket.Id)
            .Select(ticket => ticket.Details).Take(8).Distinct()
            .OrderBy(details => details.Label).Select(details => details.Shipping).Take(4).Distinct()
            .Select(address => address.Lines).ToQueryString();

        Assert.Contains("'/Label'", sql);
        Assert.Contains("FETCH FIRST 8 ROWS ONLY", sql);
        Assert.Contains("FETCH FIRST 4 ROWS ONLY", sql);
    }

    /// <summary>Equal lengths may come from different strings. Test distinctness before computing LENGTH.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CountsAllEarlierRowsButEliminatesOnlyEqualValues(bool descending)
    {
        using ArchiveContext context = new ArchiveContext();
        IQueryable<Ticket> tickets = context.Set<Ticket>().Where(ticket => ticket.Id > 2);
        IOrderedQueryable<Ticket> ordered = descending ? tickets.OrderByDescending(ticket => ticket.Id)
            : tickets.OrderBy(ticket => ticket.Id);
        string sql = ordered.Select(ticket => ticket.Details.Shipping.City).Take(3)
            .Distinct().Select(city => city.Length).ToQueryString();

        Assert.Contains("SELECT LENGTH(SUBSTRING(", sql);
        Assert.Contains("SELECT COUNT(*)", sql);
        Assert.Contains("NOT EXISTS", sql);
        Assert.Contains(descending ? "\"oe_group\".\"Id\" > \"t\".\"Id\"" : "\"oe_group\".\"Id\" < \"t\".\"Id\"", sql);
        Assert.Contains(" IS NULL", sql);
        Assert.Contains("'/address~1ship/City'", sql);
        Assert.Equal(3, sql.Split(" > 2").Length - 1);
        Assert.DoesNotContain("FETCH FIRST", sql);
    }

    /// <summary>Rows before an offset must not remove equal values in the requested page.</summary>
    [Fact]
    public void DoesNotDeduplicateAgainstSkippedRows()
    {
        using ArchiveContext context = new ArchiveContext();
        string sql = context.Set<Ticket>().OrderBy(ticket => ticket.Id).Select(ticket => ticket.Details.Label)
            .Skip(1).Take(3).Distinct().Select(value => value.Length).ToQueryString();

        Assert.Contains("OFFSET 1", sql);
        Assert.Contains("SELECT DISTINCT", sql);
        Assert.DoesNotContain("NOT EXISTS", sql);
    }

    private sealed class ArchiveContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);
            optionsBuilder.UseOpenEdge("DSN=Offline");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Ticket>(entity =>
            {
                entity.ToTable("Tickets", "Support");
                entity.OwnsOne(ticket => ticket.Details, details =>
                {
                    details.ToJson();
                    details.OwnedEntityType.SetContainerColumnType("varchar(4096)");
                    details.OwnsOne(value => value.Shipping, address =>
                    {
                        address.HasJsonPropertyName("address/ship");
                        address.OwnsMany(location => location.Lines);
                    });
                });
            });
        }
    }

    private sealed class Ticket
    {
        public int Id { get; set; }
        public required Detail Details { get; set; }
    }

    private sealed class Detail
    {
        public required string Label { get; set; }
        public required Address Shipping { get; set; }
    }

    private sealed class Address
    {
        public required string City { get; set; }
        public List<Line> Lines { get; set; } = [];
    }

    private sealed class Line
    {
        public required string Text { get; set; }
    }
}
