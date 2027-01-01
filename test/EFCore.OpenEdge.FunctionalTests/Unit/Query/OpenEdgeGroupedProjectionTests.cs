using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks the scope of aggregate expressions referenced by another query.</summary>
public sealed class OpenEdgeGroupedProjectionTests
{
    /// <summary>The child must see the computed key from one row per month.</summary>
    [Fact]
    public void ReusesComputedGroupKeyForCorrelatedSum()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.GroupBy(order => order.OrderDate.Value.Month)
            .Select(group => new { Month = group.Key, Total = group.Sum(order => order.Id) })
            .Select(result => new
            {
                result.Month,
                result.Total,
                Payment = context.Orders.Where(order => order.OrderDate.Value.Month == result.Month).Sum(order => order.Id)
            }).ToQueryString();

        Assert.Contains("\"oe_group\".\"oe_value0\" AS \"Month\"", sql);
        Assert.Matches("(?s)WHERE .*MONTH\\(.* = \"oe_group\"[.]\"oe_value0\".*FROM \\(.*SUM\\(.*GROUP BY", sql);
        Assert.Contains("), 0) AS \"Payment\"", sql);
    }

    /// <summary>The outer maximum is evaluated once, independently of the child filter and its null compensation.</summary>
    [Fact]
    public void ComputesParentAggregateBeforeFilteringTheChild()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.GroupBy(order => order.CustomerId)
            .Select(group => new
            {
                group.Key,
                Highest = group.Max(order => order.Id),
                Latest = context.Orders.Where(order => order.CustomerId == group.Max<Order, int>(parent => parent.Id) * 6)
                    .Max(order => (int?)order.Id)
            }).ToQueryString();

        Assert.Contains("\"oe_group\".\"oe_value1\" AS \"Highest\"", sql);
        Assert.Contains("\"CustomerId\" = (\"oe_group\".\"oe_value1\" * 6)", sql);
        Assert.Contains("MAX(\"o\".\"Id\") AS \"oe_value1\"", sql);
        Assert.DoesNotContain("COALESCE", sql);
        Assert.DoesNotContain("oe_value2", sql);
    }

    /// <summary>An empty child group still supplies null to the default outside the arithmetic.</summary>
    [Fact]
    public void RetainsEmptyGroupDefaultForSingleFilteredKey()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.GroupBy(order => order.CustomerId)
            .Select(group => new
            {
                group.Key,
                Total = context.Customers.Where(customer => customer.City == "Seattle")
                    .GroupBy(customer => customer.City)
                    .Select(customers => customers.Count() + group.Min(order => order.Id))
                    .OrderBy(value => 1).FirstOrDefault()
            }).ToQueryString();

        Assert.Matches("(?s)COALESCE\\(\\(.*COUNT\\(\\*\\).*WHERE .*'Seattle'.*GROUP BY .*\"City\"\\) \\+ \"oe_group\"[.]\"oe_value1\", 0\\)", sql);
        Assert.Contains("MIN(\"o\".\"Id\") AS \"oe_value1\"", sql);
        Assert.DoesNotContain("FETCH FIRST", sql);
        Assert.DoesNotContain("ORDER BY", sql);
    }

    /// <summary>A different filter column cannot establish uniqueness of a child group.</summary>
    [Fact]
    public void KeepsFirstWhenMultipleChildGroupsArePossible()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.GroupBy(order => order.CustomerId)
            .Select(group => new
            {
                group.Key,
                Total = context.Customers.Where(customer => customer.Age == 30)
                    .GroupBy(customer => customer.City)
                    .Select(customers => customers.Count() + group.Min(order => order.Id))
                    .OrderBy(value => 1).FirstOrDefault()
            }).ToQueryString();

        Assert.Contains("FETCH FIRST 1", sql);
        Assert.DoesNotContain("oe_group", sql);
    }

    /// <summary>Without a correlation the engine can compute both aggregates in their original scopes.</summary>
    [Fact]
    public void KeepsIndependentAggregatesInPlace()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.GroupBy(order => order.CustomerId)
            .Select(group => new
            {
                group.Key,
                Highest = group.Max(order => order.Id),
                Latest = context.Orders.Where(order => order.CustomerId == 10).Max(order => (int?)order.Id)
            }).ToQueryString();

        Assert.Contains("GROUP BY", sql);
        Assert.DoesNotContain("oe_group", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new ECommerceTestContext(options);
    }
}
