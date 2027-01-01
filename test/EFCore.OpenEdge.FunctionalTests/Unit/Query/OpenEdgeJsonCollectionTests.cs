using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks server-side composition over both kinds of structured JSON array.</summary>
public sealed class OpenEdgeJsonCollectionTests
{
    /// <summary>Predicate counts keep their root correlation and the mapped integer conversion.</summary>
    [Fact]
    public void CountsMatchingComplexElements()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>().Where(record => record.Readings.Count(value => value.Amount > 59) == 2)
            .ToQueryString();
        Assert.DoesNotContain("COUNT(*)", sql);
        Assert.Contains("'/Amount'", sql);
        Assert.Contains("CAST(59 AS VARCHAR", sql);
        Assert.Contains("'!GT:0:'", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
        Assert.Contains("\"Support\".\"EF_JSON_TOKEN\"", sql);
    }

    /// <summary>Flattening an owned array must retain the JSON element for the no-tracking shaper.</summary>
    [Fact]
    public void ProjectsOwnedCollection()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>().AsNoTracking().SelectMany(record => record.Lines).ToQueryString();
        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("\"Lines\"", sql);
        Assert.Contains("EF_JSON_TOKEN", sql);
    }

    /// <summary>Identity resolution cannot assign the same owner-only key to every element of an owned array.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RejectsIdentityResolutionOfFlattenedOwnedElements(bool wrapped)
    {
        using JsonContext context = CreateContext();
        IQueryable<Line> items = context.Set<Record>().SelectMany(record => record.Lines).AsNoTrackingWithIdentityResolution();
        IQueryable query = wrapped ? items.Select(item => new { Item = item }) : items;
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => query.ToQueryString());
        Assert.Equal(RelationalStrings.JsonProjectingQueryableOperationNoTrackingWithIdentityResolution(
            nameof(QueryTrackingBehavior.NoTrackingWithIdentityResolution)), error.Message);
    }

    /// <summary>Only the final entity shaper needs an identity. Scalar projections still use server-side extraction.</summary>
    [Fact]
    public void ProjectsFlattenedScalarWithIdentityResolution()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>().AsNoTrackingWithIdentityResolution()
            .SelectMany(record => record.Lines).Select(line => line.Quantity).ToQueryString();

        Assert.Contains("EF_JSON_TOKEN", sql);
        Assert.Contains("'/Quantity'", sql);
    }

    /// <summary>An explicit position in the original JSON path can supply a stable element identity.</summary>
    [Fact]
    public void ProjectsAnIndexedOwnedElementWithIdentityResolution()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>().AsNoTrackingWithIdentityResolution()
            .Select(record => record.Lines[0]).ToQueryString();

        Assert.Contains("'/0'", sql);
    }

    /// <summary>A scalar projected from a flattened complex value has no entity identity to merge.</summary>
    [Fact]
    public void ProjectsFlattenedComplexMembersWithIdentityResolution()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>().AsNoTrackingWithIdentityResolution()
            .SelectMany(record => record.Readings).Select(item => item.Amount).ToQueryString();

        Assert.Contains("EF_JSON_TOKEN", sql);
        Assert.Contains("'/Amount'", sql);
    }

    /// <summary>Complex arrays have no entity ownership restriction when tracking.</summary>
    [Fact]
    public void ProjectsComplexCollection()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>().SelectMany(record => record.Readings).ToQueryString();
        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("\"Readings\"", sql);
        Assert.Contains("EF_JSON_TOKEN", sql);
    }

    /// <summary>Tracking an owned element still requires its owner to be in the result.</summary>
    [Fact]
    public void AppliesOwnedTrackingRules()
    {
        using JsonContext context = CreateContext();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => context.Set<Record>().SelectMany(record => record.Lines).ToQueryString());
        Assert.Contains("A tracking query is attempting to project an owned", error.Message);
    }

    /// <summary>The length request and the element lookup must use the same nested path.</summary>
    [Fact]
    public void ProjectsNestedCollection()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>().AsNoTracking().SelectMany(record => record.Details.Lines).ToQueryString();
        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("'#/Lines'", sql);
        Assert.Contains("'/Lines/'", sql);
        Assert.Contains("\"Details\"", sql);
    }

    /// <summary>Correlating an ordinal subquery through a TPC union can close an OpenEdge table cursor.</summary>
    [Fact]
    public void CountsOnceOverTheCombinedConcreteRows()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Meter>().Where(meter => meter.Values.Count(value => value.Amount > 59) == 2)
            .ToQueryString();
        Assert.Equal(1, sql.Split("EF_JSON_TOKEN").Length - 1);
        Assert.Contains("UNION ALL", sql);
        Assert.Contains("'!GT:0:'", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
        Assert.DoesNotContain("COUNT(*)", sql);
    }

    /// <summary>Unfiltered counts must measure the entire nested collection without joining a row per element.</summary>
    [Fact]
    public void CountsAllNestedElements()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>().Where(record => record.Details.Lines.Count == 2).ToQueryString();
        Assert.Contains("'#/Lines'", sql);
        Assert.Contains("COALESCE(", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>The comparison value stays a parameter when the same query is reused for another threshold.</summary>
    [Fact]
    public void PreservesTheParameterInANestedFilter()
    {
        using JsonContext context = CreateContext();
        int threshold = 12;
        string sql = context.Set<Record>()
            .Where(record => record.Details.Lines.Count(line => line.Quantity <= threshold) > 0)
            .ToQueryString();
        Assert.Contains("'!LE:1:'", sql);
        Assert.Contains("CAST(? AS VARCHAR", sql);
        Assert.Contains("'/Lines/Quantity'", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>LINQ inequality includes elements whose property is null or missing.</summary>
    [Fact]
    public void CountsEveryElementExceptEqualValues()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>()
            .Where(record => record.Readings.Where(reading => reading.OptionalAmount != 8).Count() == 2)
            .ToQueryString();

        Assert.Contains("'#'", sql);
        Assert.Contains(" - CAST(", sql);
        Assert.Contains("'!EQ:0:'", sql);
        Assert.Contains("'/OptionalAmount'", sql);
        Assert.Contains("COALESCE(", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>A reversed comparison must use the correct nested array and preserve the bound parameter.</summary>
    [Fact]
    public void BindsTheValueComparedToANestedOptionalField()
    {
        using JsonContext context = CreateContext();
        int threshold = 8;
        string sql = context.Set<Record>()
            .Where(record => record.Details.Lines.Any(line => threshold != line.Discount))
            .ToQueryString();

        Assert.Contains("'#/Lines'", sql);
        Assert.Contains("'!EQ:1:'", sql);
        Assert.Contains("'/Lines/Discount'", sql);
        Assert.Contains("CAST(? AS VARCHAR", sql);
        Assert.Contains(" > 0", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>EF processes a null argument as a null test, even after compiling the same query for a value.</summary>
    [Fact]
    public void KeepsANullParameterAsAnIsNotNullTest()
    {
        using JsonContext context = CreateContext();
        int? threshold = 8;
        IQueryable<Record> records = context.Set<Record>()
            .Where(record => record.Readings.Count(reading => reading.OptionalAmount != threshold) == 2);

        string bound = records.ToQueryString();
        threshold = null;
        string missing = records.ToQueryString();

        Assert.Contains("'!EQ:0:'", bound);
        Assert.Contains("CAST(? AS VARCHAR", bound);
        Assert.DoesNotContain("'!EQ:0:'", missing);
        Assert.Contains(" IS NOT NULL", missing);
    }

    /// <summary>SQL inequality excludes nulls when the application opts into relational null semantics.</summary>
    [Fact]
    public void RelationalInequalityExcludesMissingValues()
    {
        using JsonContext context = CreateContext(relationalNulls: true);
        string sql = context.Set<Record>()
            .Where(record => record.Readings.Count(reading => reading.OptionalAmount != 8) == 2)
            .ToQueryString();

        Assert.Contains("'!NE:0:'", sql);
        Assert.DoesNotContain("'!EQ:0:'", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>An independent null check cannot be folded into the comparison of another property.</summary>
    [Fact]
    public void PreservesANullTestAgainstAnotherField()
    {
        using JsonContext context = CreateContext(relationalNulls: true);
        string sql = context.Set<Record>().Where(record =>
            record.Readings.Count(reading => reading.Amount != 8 || reading.OptionalAmount == null) == 2)
            .ToQueryString();

        Assert.Contains("SYSCALCTABLE", sql);
        Assert.Contains("'/OptionalAmount'", sql);
        Assert.Contains("'/Amount'", sql);
        Assert.Contains(" IS NULL", sql);
        Assert.DoesNotContain("'!EQ:0:'", sql);
    }

    /// <summary>Array existence checks keep an integer parameter bound outside the ordinal source.</summary>
    [Fact]
    public void ComparesTheNumberOfMatchingElements()
    {
        using JsonContext context = CreateContext();
        int expected = 3;
        string sql = context.Set<Record>().Where(record => record.Readings.Any(value => value.Amount == expected))
            .ToQueryString();

        Assert.Contains("'!EQ:0:'", sql);
        Assert.Contains("CAST(? AS VARCHAR", sql);
        Assert.Contains("'/Amount'", sql);
        Assert.Contains("COALESCE(", sql);
        Assert.Contains(" > 0", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>Missing documents count as empty and satisfy a negated existence predicate.</summary>
    [Fact]
    public void NegatesTheEntireExistenceTest()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>()
            .Where(record => !record.Details.Lines.Any(line => line.Quantity >= 1)).ToQueryString();

        Assert.Contains("'!GE:1:'", sql);
        Assert.Contains("'/Lines/Quantity'", sql);
        Assert.Contains("COALESCE(", sql);
        Assert.Contains("NOT", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>A second condition cannot be dropped when counting the matching rows.</summary>
    [Fact]
    public void KeepsBothConditionsOnTheOrdinalSource()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>()
            .Where(record => record.Readings.Any(value => value.Amount > 1 && value.Amount < 9)).ToQueryString();

        Assert.Contains("EXISTS", sql);
        Assert.Contains(" > 1", sql);
        Assert.Contains(" < 9", sql);
        Assert.Contains("SYSCALCTABLE", sql);
    }

    /// <summary>The mask is applied before a predicate following Distinct on owned elements.</summary>
    [Fact]
    public void CountsDistinctNestedObjects()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>().Where(record => record.Details.Lines.Distinct()
            .Count(line => line.Quantity == 3) == 1).ToQueryString();

        Assert.Contains("'^/Lines'", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Contains("'/Quantity'", sql);
        Assert.Contains("\"_ord\" + 2", sql);
        Assert.DoesNotContain("SELECT DISTINCT", sql);
    }

    /// <summary>Projection keeps the original ordinal so EF can materialize the surviving object.</summary>
    [Fact]
    public void ProjectsDistinctOwnedElements()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>().OrderBy(record => record.Id)
            .Select(record => record.Lines.Distinct()).AsNoTracking().ToQueryString();

        Assert.Contains("'^'", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("\"_ord\" + 2", sql);
        Assert.DoesNotContain("APPLY", sql);
        Assert.DoesNotContain("SELECT DISTINCT", sql);
    }

    /// <summary>Complex values lose their collection identifier under DISTINCT, regardless of tracking.</summary>
    [Theory]
    [InlineData(QueryTrackingBehavior.TrackAll)]
    [InlineData(QueryTrackingBehavior.NoTracking)]
    public void RejectsDistinctComplexCollectionWithoutAnElementIdentifier(QueryTrackingBehavior tracking)
    {
        using JsonContext context = CreateContext();
        context.ChangeTracker.QueryTrackingBehavior = tracking;
        IQueryable<List<Reading>> query = context.Set<Record>().OrderBy(record => record.Id)
            .Select(record => record.Readings.Distinct().ToList());

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => query.ToQueryString());
        Assert.Equal(RelationalStrings.InsufficientInformationToIdentifyElementOfCollectionJoin, error.Message);
    }

    /// <summary>Owned elements keep their identity and still require their owner for tracking.</summary>
    [Fact]
    public void RequiresTheOwnerForTrackingDistinctOwnedElements()
    {
        using JsonContext context = CreateContext();
        IQueryable<List<Line>> query = context.Set<Record>().OrderBy(record => record.Id)
            .Select(record => record.Lines.Distinct().ToList());

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => query.ToQueryString());
        Assert.Equal(CoreStrings.OwnedEntitiesCannotBeTrackedWithoutTheirOwner, error.Message);
    }

    /// <summary>Complex objects use value equality without adding the ordinal to their comparison.</summary>
    [Fact]
    public void CountsDistinctComplexElements()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>().Where(record => record.Readings.Distinct().Count() == 2).ToQueryString();

        Assert.Contains("'^'", sql);
        Assert.Contains("COALESCE(LENGTH(REPLACE(SUBSTRING(", sql);
        Assert.Contains(", 2), '0', '')), 0) = 2", sql);
        Assert.Equal(1, sql.Split("EF_JSON_TOKEN").Length - 1);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
        Assert.DoesNotContain("SELECT DISTINCT", sql);
    }

    /// <summary>Distinct can discard EF's automatic ordinal after filtering and projecting array elements.</summary>
    [Fact]
    public void DistinctRecognizesTheOriginalArrayOrder()
    {
        using JsonContext context = CreateContext();
        string sql = context.Set<Record>()
            .Where(record => record.Readings.Where(value => value.Amount > 0)
                .Select(value => value.Amount).Distinct().Count() > 1)
            .ToQueryString();

        Assert.Contains("SELECT DISTINCT", sql);
        Assert.Contains("'/Amount'", sql);
        Assert.DoesNotContain("ORDER BY", sql);
    }

    /// <summary>A user-defined sort still triggers EF's warning when Distinct removes that ordering.</summary>
    [Fact]
    public void DistinctStillWarnsForAnExplicitOrdering()
    {
        using JsonContext context = CreateContext();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => context.Set<Record>()
            .Where(record => record.Readings.OrderBy(value => value.Amount)
                .Select(value => value.Amount).Distinct().Count() > 1)
            .ToQueryString());

        Assert.Contains(nameof(CoreEventId.DistinctAfterOrderByWithoutRowLimitingOperatorWarning), error.Message);
    }

    private static JsonContext CreateContext(bool relationalNulls = false)
    {
        DbContextOptions<JsonContext> options = new DbContextOptionsBuilder<JsonContext>()
            .UseOpenEdge("DSN=Offline")
            .ConfigureOpenEdge(provider => provider.UseRelationalNulls(relationalNulls))
            .ConfigureWarnings(warnings => warnings.Throw(CoreEventId.DistinctAfterOrderByWithoutRowLimitingOperatorWarning))
            .Options;
        return new JsonContext(options);
    }

    private sealed class JsonContext(DbContextOptions<JsonContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Meter>(entity =>
            {
                entity.UseTpcMappingStrategy();
                entity.ToTable("Meters", "Support");
                entity.Property(record => record.Id).ValueGeneratedNever();
                entity.ComplexCollection(record => record.Values, values =>
                {
                    values.ToJson();
                    values.Metadata.ComplexType.SetContainerColumnType("varchar(4096)");
                });
            });
            modelBuilder.Entity<GasMeter>().ToTable("Gas", "Support");
            modelBuilder.Entity<WaterMeter>().ToTable("Water", "Support");
            modelBuilder.Entity<Record>(entity =>
            {
                entity.ToTable("Records", "Support");
                entity.OwnsMany(record => record.Lines, lines =>
                {
                    lines.ToJson();
                    lines.OwnedEntityType.SetContainerColumnType("varchar(4096)");
                });
                entity.OwnsOne(record => record.Details, details =>
                {
                    details.ToJson();
                    details.OwnedEntityType.SetContainerColumnType("varchar(4096)");
                    details.OwnsMany(value => value.Lines);
                });
                entity.ComplexCollection(record => record.Readings, values =>
                {
                    values.ToJson();
                    values.Metadata.ComplexType.SetContainerColumnType("varchar(4096)");
                });
            });
        }
    }

    private class Meter
    {
        public int Id { get; set; }
        public List<Reading> Values { get; set; } = [];
    }

    private sealed class WaterMeter : Meter;
    private sealed class GasMeter : Meter;

    private sealed class Record
    {
        public int Id { get; set; }
        public List<Line> Lines { get; set; } = [];
        public List<Reading> Readings { get; set; } = [];
        public required Detail Details { get; set; }
    }

    private sealed class Detail
    {
        public List<Line> Lines { get; set; } = [];
    }

    private sealed class Line
    {
        public int Quantity { get; set; }
        public int? Discount { get; set; }
    }

    private sealed class Reading
    {
        public int Amount { get; set; }
        public int? OptionalAmount { get; set; }
    }
}
