using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks the result widths required by EF's typed ODBC reads.</summary>
public sealed class OpenEdgeIntegralProjectionTests
{
    /// <summary>SQL integer constants would otherwise promote both byte and short branches to INTEGER.</summary>
    [Fact]
    public void CastsSmallIntegerAndEnumCasesToTheirStoreType()
    {
        using ProjectionContext context = CreateContext();
        string sql = context.Set<Item>().Select(item => new
        {
            ByteValue = item.Id > 0 ? (byte)1 : (byte)2,
            ShortValue = item.Id > 0 ? (short)-1 : (short)2,
            EnumValue = item.Id > 0 ? Availability.Ready : Availability.None,
            Mixed = item.Id > 0 ? item.State : Availability.None
        }).ToQueryString();

        Assert.Matches("CAST\\(CASE\\s+WHEN .* THEN 1\\s+ELSE 2\\s+END AS smallint\\) AS \"ByteValue\"", sql);
        Assert.Matches("CAST\\(CASE\\s+WHEN .* THEN -1\\s+ELSE 2\\s+END AS smallint\\) AS \"ShortValue\"", sql);
        Assert.Matches("CAST\\(CASE\\s+WHEN .* THEN 1\\s+ELSE 0\\s+END AS smallint\\) AS \"EnumValue\"", sql);
        Assert.Matches("CAST\\(CASE\\s+WHEN .* THEN .*\"State\"\\s+ELSE 0\\s+END AS smallint\\) AS \"Mixed\"", sql);
    }

    /// <summary>OpenEdge infers COALESCE width from its final input, before any outer cast.</summary>
    [Fact]
    public void GivesTheFallbackTheMappedIntegerWidth()
    {
        using ProjectionContext context = CreateContext();
        string sql = context.Set<Item>().Select(item => new
        {
            Quantity = item.Quantity ?? (short)0,
            Owner = item.Owner ?? 0U,
            Score = item.Score ?? 0
        }).ToQueryString();

        Assert.Contains("\"Quantity\", CAST(0 AS smallint))", sql);
        Assert.Contains("\"Owner\", CAST(0 AS bigint))", sql);
        Assert.Contains("\"Score\", 0)", sql);
    }

    /// <summary>Materialized columns already have the right type. Keep their nullability and index access.</summary>
    [Fact]
    public void LeavesMappedColumnsIntact()
    {
        using ProjectionContext context = CreateContext();
        string sql = context.Set<Item>().Select(item => new { item.Quantity, item.State, item.Owner }).ToQueryString();

        Assert.DoesNotContain("CAST(", sql);
        Assert.DoesNotContain("COALESCE(", sql);
    }

    private static ProjectionContext CreateContext()
    {
        DbContextOptions<ProjectionContext> options = new DbContextOptionsBuilder<ProjectionContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new ProjectionContext(options);
    }

    private sealed class ProjectionContext(DbContextOptions<ProjectionContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Item>();
    }

    private sealed class Item
    {
        public int Id { get; set; }
        public Availability State { get; set; }
        public short? Quantity { get; set; }
        public uint? Owner { get; set; }
        public int? Score { get; set; }
    }

    private enum Availability : byte
    {
        None,
        Ready
    }
}
