using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies scalar predicates over JSON primitive collections without accessing a database.</summary>
public sealed class OpenEdgePrimitiveCollectionTests
{
    /// <summary>Delimiter boundaries distinguish signed integer values from longer values containing the same digits.</summary>
    [Fact]
    public void IntegerMembershipMatchesCompleteTokens()
    {
        using CollectionContext context = CreateContext();
        string sql = context.Set<Sample>().Where(sample => sample.Measurements.Contains(-10))
            .Select(sample => sample.Id).ToQueryString();

        Assert.Contains("LOCATE(", sql);
        Assert.Contains("',-10,'", sql);
        Assert.Contains("'-0'", sql);
        Assert.Contains("'['", sql);
        Assert.Contains("']'", sql);
        Assert.Contains("CHR(9)", sql);
        Assert.Contains("CHR(10)", sql);
        Assert.Contains("CHR(13)", sql);
    }

    /// <summary>Null and boolean elements use unquoted JSON tokens.</summary>
    [Fact]
    public void NullableIntegersAndBooleansUseJsonLiterals()
    {
        using CollectionContext context = CreateContext();
        string sql = context.Set<Sample>()
            .Where(sample => sample.Readings.Contains(null) && sample.Flags.Contains(false))
            .Select(sample => sample.Id).ToQueryString();

        Assert.Contains("',null,'", sql);
        Assert.Contains("',false,'", sql);
    }

    /// <summary>Both empty and populated arrays use their compacted length and number of separators.</summary>
    [Fact]
    public void CountsElementsAndTestsNonemptyArrays()
    {
        using CollectionContext context = CreateContext();
        string sql = context.Set<Sample>().Where(sample =>
                sample.Readings.Length == 0 && sample.Measurements.Count == 3 && sample.Flags.Any())
            .Select(sample => sample.Id).ToQueryString();

        Assert.Contains("CASE", sql);
        Assert.Contains("LENGTH(RTRIM(", sql);
        Assert.Contains("REPLACE(", sql);
        Assert.Contains("\"Readings\"", sql);
        Assert.Contains("\"Measurements\"", sql);
        Assert.Contains("\"Flags\"", sql);
    }

    /// <summary>A nullable search column can match either a number or a JSON null.</summary>
    [Fact]
    public void MatchesNullableColumnValues()
    {
        using CollectionContext context = CreateContext();
        string sql = context.Set<Sample>().Where(sample => sample.Readings.Contains(sample.SoughtValue))
            .Select(sample => sample.Id).ToQueryString();

        Assert.Contains("LOCATE(", sql);
        Assert.Contains("\"SoughtValue\" IS NULL", sql);
        Assert.Contains("',null,'", sql);
        Assert.Contains("CONCAT(", sql);
    }

    /// <summary>Captured values remain bound parameters when constructing the token.</summary>
    [Fact]
    public void ParameterizedMembershipPreservesTheBoundValue()
    {
        using CollectionContext context = CreateContext();
        int sought = 379;
        using DbCommand command = context.Set<Sample>().Where(sample => sample.Measurements.Contains(sought))
            .Select(sample => sample.Id).CreateDbCommand();

        Assert.Contains("LOCATE(", command.CommandText);
        Assert.DoesNotContain("379", command.CommandText);
        Assert.Equal(sought, command.Parameters[0].Value);
    }

    /// <summary>An indexed read uses the two delimiter ordinals even when the requested element is absent.</summary>
    [Fact]
    public void ReadsIntegerElementsWithoutExpandingTheArray()
    {
        using CollectionContext context = CreateContext();
        string sql = context.Set<Sample>().Where(sample => sample.Measurements.ElementAt(1) == -10)
            .Select(sample => sample.Id).ToQueryString();

        Assert.Contains("SUBSTRING(", sql);
        Assert.Contains("INSTR(", sql);
        Assert.Contains("',', 1, 2)", sql);
        Assert.Contains("',', 1, 3)", sql);
        Assert.Contains("GREATEST(0,", sql);
        Assert.Contains("'null'", sql);
        Assert.Contains("AS INTEGER)", sql, System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Large indexes have a fixed-size query and do not allocate a row for each skipped value.</summary>
    [Fact]
    public void ReadsDistantNullableElementByOrdinal()
    {
        using CollectionContext context = CreateContext();
        string sql = context.Set<Sample>().Where(sample => sample.Readings[999] == null)
            .Select(sample => sample.Id).ToQueryString();

        Assert.Contains("',', 1, 1000)", sql);
        Assert.Contains("',', 1, 1001)", sql);
        Assert.Contains("IS NULL", sql);
    }

    /// <summary>Defaults are restored after converting an optional scalar, including boolean tokens.</summary>
    [Fact]
    public void RestoresDefaultBooleanAfterReadingTheFirstToken()
    {
        using CollectionContext context = CreateContext();
        string sql = context.Set<Sample>().Where(sample => sample.Flags.FirstOrDefault())
            .Select(sample => sample.Id).ToQueryString();

        Assert.Contains("INSTR(", sql);
        Assert.Contains("'true'", sql);
        Assert.Contains("'false'", sql);
        Assert.Contains("COALESCE(", sql);
    }

    /// <summary>Correlated indexes must be bounded before calculating either delimiter ordinal.</summary>
    [Fact]
    public void BoundsColumnIndexBeforeAddingOffsets()
    {
        using CollectionContext context = CreateContext();
        string sql = context.Set<Sample>()
            .Where(sample => sample.Measurements.ElementAtOrDefault(sample.Id) == 0)
            .Select(sample => sample.Id).ToQueryString();

        Assert.Contains("INSTR(", sql);
        Assert.Contains("CASE", sql);
        Assert.Contains("\"Id\" < 0", sql);
        Assert.Contains("\"Id\" > ", sql);
        Assert.Contains("COALESCE(", sql);
    }

    /// <summary>Slicing before a membership test retains both delimiters for boundary elements.</summary>
    [Fact]
    public void SlicesTheArrayBeforeSearching()
    {
        using CollectionContext context = CreateContext();
        string sql = context.Set<Sample>()
            .Where(sample => sample.Measurements.Skip(1).Take(2).Contains(11))
            .Select(sample => sample.Id).ToQueryString();

        Assert.Contains("SUBSTRING(SUBSTRING(", sql);
        Assert.Contains("INSTR(", sql);
        Assert.Contains("NULLIF(", sql);
        Assert.Contains("COALESCE(", sql);
        Assert.Contains("LOCATE(',11,'", sql);
    }

    private static CollectionContext CreateContext()
    {
        DbContextOptions<CollectionContext> options = new DbContextOptionsBuilder<CollectionContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new CollectionContext(options);
    }

    private sealed class CollectionContext(DbContextOptions<CollectionContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Sample>();
        }
    }

    private sealed class Sample
    {
        public int Id { get; set; }
        public int? SoughtValue { get; set; }
        public int?[] Readings { get; set; } = [];
        public List<int> Measurements { get; set; } = [];
        public bool[] Flags { get; set; } = [];
    }
}
