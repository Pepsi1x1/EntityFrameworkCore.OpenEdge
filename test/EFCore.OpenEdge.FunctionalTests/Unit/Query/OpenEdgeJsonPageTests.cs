#nullable enable

using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks scope and empty-row semantics of nested documents projected from a page.</summary>
public sealed class OpenEdgeJsonPageTests
{
    /// <summary>The nested owned instance retains its key, order and optional document guard.</summary>
    [Fact]
    public void ProjectsNestedOwnedInstanceFromOptionalDocument()
    {
        using DocumentContext context = new DocumentContext();
        IQueryable<Ticket> tickets = context.Set<Ticket>().AsNoTracking();
        string sql = tickets.Select(ticket => tickets.OrderBy(other => other.Id)
            .Select(other => other.Details!.Contact).FirstOrDefault()).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("\"Details\" AS \"c\"", sql);
        Assert.Contains("\"c\" IS NULL THEN '0'", sql);
        Assert.Contains("\"Support\".\"EF_JSON_TOKEN\"", sql);
        Assert.DoesNotContain("EF_JSON_TOKEN", sql.Split("LEFT JOIN")[1]);
        Assert.Contains("'/Contact'", sql);
        Assert.Contains("ORDER BY", sql);
        Assert.Contains("FETCH FIRST 1 ROWS ONLY", sql);
    }

    /// <summary>A filtered independent page may be empty and must preserve the outer ticket.</summary>
    [Fact]
    public void ProjectsNestedComplexInstanceFromRequiredDocument()
    {
        using DocumentContext context = new DocumentContext();
        IQueryable<Ticket> tickets = context.Set<Ticket>();
        string sql = tickets.Select(ticket => tickets.Where(other => other.Id > 9)
            .OrderByDescending(other => other.Id).Select(other => other.Route.Destination)
            .FirstOrDefault()).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("'/Destination'", sql);
        Assert.Contains("\"Support\".\"EF_JSON_TOKEN\"", sql);
        Assert.DoesNotContain("EF_JSON_TOKEN", sql.Split("LEFT JOIN")[1]);
        Assert.Contains(" > 9", sql);
        Assert.Contains(" DESC", sql);
        Assert.Contains("FETCH FIRST 1 ROWS ONLY", sql);
    }

    /// <summary>A path over the outer ticket cannot become a page shared by all rows.</summary>
    [Fact]
    public void PreservesTheScopeOfAnOuterDocument()
    {
        using DocumentContext context = new DocumentContext();
        IQueryable<Ticket> tickets = context.Set<Ticket>();
        string sql = tickets.Select(ticket => tickets.OrderBy(other => other.Id)
            .Select(other => new { other.Id, ticket.Route.Destination }).FirstOrDefault()).ToQueryString();

        Assert.Contains("\"t\".\"Route\"", sql);
        Assert.Contains("'/Destination'", sql);
        Assert.DoesNotContain("ON 1 = 1", sql);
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
            modelBuilder.Entity<Ticket>(entity =>
            {
                entity.ToTable("Tickets", "Support");
                entity.OwnsOne(ticket => ticket.Details, details =>
                {
                    details.ToJson();
                    details.OwnedEntityType.SetContainerColumnType("varchar(4096)");
                    details.OwnsOne(value => value.Contact);
                });
                entity.ComplexProperty(ticket => ticket.Route, route =>
                {
                    route.ToJson();
                    route.Metadata.ComplexType.SetContainerColumnType("varchar(4096)");
                    route.ComplexProperty(value => value.Destination);
                });
            });
        }
    }

    private sealed class Ticket
    {
        public int Id { get; set; }
        public Details? Details { get; set; }
        public required Route Route { get; set; }
    }

    private sealed class Details
    {
        public required Contact Contact { get; set; }
    }

    private sealed class Contact
    {
        public required string Name { get; set; }
    }

    private sealed class Route
    {
        public required Address Destination { get; set; }
    }

    private sealed class Address
    {
        public required string City { get; set; }
    }
}
