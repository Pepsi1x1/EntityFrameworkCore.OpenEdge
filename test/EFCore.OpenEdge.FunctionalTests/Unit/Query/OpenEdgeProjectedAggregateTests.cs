using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks scalar results when a correlated aggregate returns no physical row.</summary>
public sealed class OpenEdgeProjectedAggregateTests
{
    /// <summary>The zero default must be outside the child query and before further arithmetic.</summary>
    [Fact]
    public void DefaultsEmptyCountsAndSumsBeforeUsingThem()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => new
        {
            Count = customer.Orders.Count(),
            Sum = customer.Orders.Sum(order => order.Id) + 1
        }).ToQueryString();

        Assert.Matches("COALESCE\\(\\(\\s*SELECT CAST\\(COUNT", sql);
        Assert.Matches("COALESCE\\(\\(\\s*SELECT COALESCE\\(CAST\\(SUM", sql);
        Assert.Contains("), 0) + 1", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>A nullable maximum over an empty set must remain null.</summary>
    [Fact]
    public void LeavesEmptyMaximaNullable()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => customer.Orders.Max(order => (int?)order.Id))
            .ToQueryString();

        Assert.Contains("MAX(", sql);
        Assert.DoesNotContain("COALESCE", sql);
    }

    /// <summary>A missing optional match must not wipe out a count on the principal.</summary>
    [Fact]
    public void CountsThePrincipalCollectionBeforeTheOptionalJoin()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (from customer in context.Customers
                      join order in context.Orders on customer.Id equals order.Id into matches
                      from match in matches.DefaultIfEmpty()
                      select new { match.Status, Total = customer.Orders.Count() }).ToQueryString();

        Assert.Contains("GROUP BY", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Contains("COALESCE(\"oe_totals\".\"oe_value\", 0)", sql);
        Assert.Contains("LEFT JOIN", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new ECommerceTestContext(options);
    }
}
