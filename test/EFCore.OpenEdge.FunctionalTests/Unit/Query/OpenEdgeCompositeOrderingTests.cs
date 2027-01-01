using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies stable ordering of entities sharing the first part of a composite key.</summary>
public sealed class OpenEdgeCompositeOrderingTests
{
    /// <summary>Rows within each ordered group follow the remaining key columns.</summary>
    [Fact]
    public void CompletesPartialKeyInModelOrder()
    {
        using OrderContext context = CreateContext();
        string sql = context.Set<Detail>().OrderByDescending(item => item.OrderId).ToQueryString();

        Assert.Matches("""ORDER BY "\w+"\."OrderId" DESC, "\w+"\."Line", "\w+"\."Part"\s*$""", sql);
    }

    /// <summary>Explicit secondary ordering takes precedence over key order.</summary>
    [Fact]
    public void RetainsExplicitSecondaryOrder()
    {
        using OrderContext context = CreateContext();
        string sql = context.Set<Detail>().OrderBy(item => item.OrderId)
            .ThenByDescending(item => item.Part).ToQueryString();

        Assert.Matches("""ORDER BY "\w+"\."OrderId", "\w+"\."Part" DESC\s*$""", sql);
    }

    /// <summary>Queries that omit a key component keep their original ordering.</summary>
    [Fact]
    public void LeavesScalarProjectionUnchanged()
    {
        using OrderContext context = CreateContext();
        string sql = context.Set<Detail>().OrderBy(item => item.OrderId).Select(item => item.Line).ToQueryString();

        Assert.Matches("""ORDER BY "\w+"\."OrderId"\s*$""", sql);
    }

    private static OrderContext CreateContext()
        => new OrderContext(new DbContextOptionsBuilder<OrderContext>().UseOpenEdge("DSN=Offline").Options);

    private sealed class OrderContext(DbContextOptions<OrderContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Detail>().HasKey(item => new { item.OrderId, item.Line, item.Part });
        }
    }

    private sealed class Detail
    {
        public int OrderId { get; set; }
        public int Line { get; set; }
        public int Part { get; set; }
    }
}
