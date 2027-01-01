#nullable enable

using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Tests numeric reductions over nested arrays in a bounded JSON document.</summary>
public sealed class OpenEdgeJsonNestedAggregateTests
{
    /// <summary>One document scan replaces the two correlated ordinal relations.</summary>
    [Fact]
    public void SumsMaximaOfOwnedGroups()
    {
        using ShippingContext context = new ShippingContext();
        string sql = context.Set<Shipment>().Select(shipment =>
            shipment.Packages.Select(package => package.Costs.Select(cost => cost.Amount).Max()).Sum()).ToQueryString();

        Assert.Contains("\"Support\".\"EF_JSON_TOKEN\"", sql);
        Assert.Contains("'$MX:0:2/costs~1list/Amount'", sql);
        Assert.Contains("UPGRADE_EF_JSON_TOKEN", sql);
        Assert.Equal(1, sql.Split("EF_JSON_TOKEN\"").Length - 1);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
        Assert.DoesNotContain("MAX(", sql);
        Assert.DoesNotContain("SUM(", sql);
    }

    /// <summary>Complex elements share the same unfiltered MIN and MAX semantics.</summary>
    [Fact]
    public void SumsMinimaOfComplexGroups()
    {
        using ShippingContext context = new ShippingContext();
        string sql = context.Set<Shipment>().Select(shipment =>
            shipment.Containers.Sum(container => container.Lines.Min(line => line.Units))).ToQueryString();

        Assert.Contains("'$MN:0:2/Lines/Units'", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>A nullable document and a nullable Int64 field retain their zero-sum behavior.</summary>
    [Fact]
    public void KeepsTheArrayDepthAndWidthInAnOptionalDocument()
    {
        using ShippingContext context = new ShippingContext();
        string sql = context.Set<Shipment>().Select(shipment => shipment.Manifest!.Packages
            .Sum(package => package.Costs.Max(cost => cost.Adjustment))).ToQueryString();

        Assert.Contains("'$MX:1:3/Packages/costs~1list/Adjustment'", sql);
        Assert.Contains("\"Manifest\" IS NULL", sql);
        Assert.Contains("bigint", sql, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>Each distinct projected array counts once, independent of the parent object's other fields.</summary>
    [Fact]
    public void CountsDistinctNestedCollections()
    {
        using ShippingContext context = new ShippingContext();
        string sql = context.Set<Shipment>().Where(shipment =>
            shipment.Containers.Select(container => container.Lines).Distinct().Count() == 2).ToQueryString();

        Assert.Contains("'^C:0/Lines'", sql);
        Assert.Contains("UPGRADE_EF_JSON_TOKEN_FOR_DISTINCT_COUNT", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
        Assert.DoesNotContain("SELECT DISTINCT", sql);
        Assert.Equal(1, sql.Split("EF_JSON_TOKEN\"").Length - 1);
    }

    /// <summary>An absent optional document contributes no distinct nested collections.</summary>
    [Fact]
    public void CountsProjectedCollectionsFromOptionalDocuments()
    {
        using ShippingContext context = new ShippingContext();
        string sql = context.Set<Shipment>().Select(shipment =>
            shipment.Load!.Containers.Select(container => container.Lines).Distinct().LongCount()).ToQueryString();

        Assert.Contains("'^C:1/Containers/Lines'", sql);
        Assert.Contains("\"Load\" IS NULL", sql);
        Assert.Contains("THEN '0'", sql);
        Assert.Contains("bigint", sql, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>String projections still use the SQL collation and filters must precede deduplication.</summary>
    [Fact]
    public void DoesNotCountOtherProjectionsAsNestedCollections()
    {
        using ShippingContext context = new ShippingContext();
        IQueryable<Shipment> shipments = context.Set<Shipment>();
        string strings = shipments.Select(shipment =>
            shipment.Containers.Select(container => container.Label).Distinct().Count()).ToQueryString();
        string filtered = shipments.Select(shipment => shipment.Containers.Where(container => container.Label == "A")
            .Select(container => container.Lines).Distinct().Count()).ToQueryString();

        Assert.DoesNotContain("'^C:", strings);
        Assert.DoesNotContain("'^C:", filtered);
        Assert.Contains("SELECT DISTINCT", strings);
        Assert.Contains("'/Label'", filtered);
    }

    /// <summary>Filtering either input changes the set of values and must survive translation.</summary>
    [Fact]
    public void DoesNotDropFiltersInsideEitherArray()
    {
        using ShippingContext context = new ShippingContext();
        IQueryable<Shipment> shipments = context.Set<Shipment>();
        string outer = shipments.Select(shipment => shipment.Packages.Where(package => package.Weight > 0)
            .Sum(package => package.Costs.Max(cost => cost.Amount))).ToQueryString();
        string inner = shipments.Select(shipment => shipment.Packages
            .Sum(package => package.Costs.Where(cost => cost.Amount > 0).Max(cost => cost.Amount))).ToQueryString();

        Assert.DoesNotContain("'$MX:", outer);
        Assert.DoesNotContain("'$MX:", inner);
        Assert.Contains(" > 0", outer);
        Assert.Contains(" > 0", inner);
    }

    private sealed class ShippingContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);
            optionsBuilder.UseOpenEdge("DSN=Offline");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Shipment>(entity =>
            {
                entity.ToTable("Shipments", "Support");
                entity.OwnsMany(shipment => shipment.Packages, packages =>
                {
                    packages.ToJson();
                    packages.OwnedEntityType.SetContainerColumnType("varchar(4096)");
                    packages.OwnsMany(package => package.Costs).HasJsonPropertyName("costs/list");
                });
                entity.OwnsOne(shipment => shipment.Manifest, manifest =>
                {
                    manifest.ToJson();
                    manifest.OwnedEntityType.SetContainerColumnType("varchar(4096)");
                    manifest.OwnsMany(value => value.Packages, packages =>
                        packages.OwnsMany(package => package.Costs).HasJsonPropertyName("costs/list"));
                });
                entity.ComplexProperty(shipment => shipment.Load, load =>
                {
                    load.ToJson();
                    load.Metadata.ComplexType.SetContainerColumnType("varchar(4096)");
                    load.ComplexCollection(value => value.Containers, containers =>
                        containers.ComplexCollection(container => container.Lines));
                });
                entity.ComplexCollection(shipment => shipment.Containers, containers =>
                {
                    containers.ToJson();
                    containers.Metadata.ComplexType.SetContainerColumnType("varchar(4096)");
                    containers.ComplexCollection(container => container.Lines);
                });
            });
        }
    }

    private sealed class Shipment
    {
        public int Id { get; set; }
        public List<Package> Packages { get; set; } = [];
        public Manifest? Manifest { get; set; }
        public Load? Load { get; set; }
        public List<Container> Containers { get; set; } = [];
    }

    private sealed class Manifest
    {
        public List<Package> Packages { get; set; } = [];
    }

    private sealed class Package
    {
        public int Weight { get; set; }
        public List<Cost> Costs { get; set; } = [];
    }

    private sealed class Cost
    {
        public int Amount { get; set; }
        public long? Adjustment { get; set; }
    }

    private sealed class Load
    {
        public int Weight { get; set; }
        public List<Container> Containers { get; set; } = [];
    }

    private sealed class Container
    {
        public string? Label { get; set; }
        public List<Line> Lines { get; set; } = [];
    }

    private sealed class Line
    {
        public int Units { get; set; }
    }
}
