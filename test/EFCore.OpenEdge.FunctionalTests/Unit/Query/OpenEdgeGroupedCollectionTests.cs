using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks equality-correlated grouping and duplicate elimination inside collection projections.</summary>
public sealed class OpenEdgeGroupedCollectionTests
{
    /// <summary>Equal quantities from different orders must be counted separately.</summary>
    [Fact]
    public void GroupedCountsRetainTheParentKeyAndFilter()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Orders.Select(order => new
        {
            order.Id,
            Counts = order.OrderItems.Where(item => item.Id > 1)
                .GroupBy(item => item.Quantity)
                .Select(group => new { group.Key, Count = group.Count() }).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Contains("\"Id\" > 1", sql);
        Assert.Matches("GROUP BY \"\\w+\"[.]\"Quantity\", \"\\w+\"[.]\"OrderId\"", sql);
        Assert.Matches("\"Id\" = \"\\w+\"[.]\"oe_key0\"", sql);
    }

    /// <summary>Duplicate elimination must operate separately for each order.</summary>
    [Fact]
    public void DistinctUsesTheParentKeyWithoutIntroducingAGroup()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Orders.Select(order => new
        {
            order.Id,
            Items = order.OrderItems.Select(item => new { item.Quantity, item.ProductId }).Distinct().ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("SELECT DISTINCT", sql);
        Assert.Contains("\"OrderId\" AS \"oe_key0\"", sql);
        Assert.DoesNotContain("GROUP BY", sql);
        Assert.Matches("\"Id\" = \"\\w+\"[.]\"oe_key0\"", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline")
            .Options;
        return new ECommerceTestContext(options);
    }
}
