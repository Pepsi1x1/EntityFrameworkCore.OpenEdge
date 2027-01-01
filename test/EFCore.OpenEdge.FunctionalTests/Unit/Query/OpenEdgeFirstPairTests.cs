using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks the first Cartesian pair used as an identifier in split collection queries.</summary>
public sealed class OpenEdgeFirstPairTests
{
    /// <summary>Both commands must select the same pair before joining the included orders.</summary>
    [Fact]
    public void TakesTheFirstCustomerAtEachOriginalOffset()
    {
        using ECommerceTestContext context = CreateContext();
        var pairs = from first in context.Customers.Include(row => row.Orders).OrderBy(row => row.Id).Take(2)
                    from second in context.Customers.Include(row => row.Orders).OrderBy(row => row.Id).Skip(2).Take(2)
                    select new { First = first, Second = second };
        string sql = pairs.Take(1).AsSplitQuery().ToQueryString();

        Assert.DoesNotContain("FETCH", sql);
        Assert.Contains("\"oe_position\" <= 1", sql);
        Assert.Contains("\"oe_position\" > 2", sql);
        Assert.Contains("\"oe_position\" <= 3", sql);

        string two = pairs.Take(2).AsSplitQuery().ToQueryString();
        Assert.Contains("FETCH FIRST 2", two);
        Assert.Contains("\"oe_position\" <= 4", two);
    }

    /// <summary>A dependent page must retain the outer reference in its own scope.</summary>
    [Fact]
    public void PreservesCorrelatedInput()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => (
            from first in context.Orders.Where(row => row.CustomerId == customer.Id).OrderBy(row => row.Id).Take(2)
            from second in context.Orders.OrderBy(row => row.Id).Skip(2).Take(2)
            orderby first.Id, second.Id
            select (int?)first.Id).FirstOrDefault()).ToQueryString();

        Assert.Matches("\"CustomerId\" = \"\\w+\"[.]\"Id\"", sql);
        Assert.Contains("FETCH FIRST 1", sql);
        Assert.Contains("\"oe_position\" <= 4", sql);
    }

    /// <summary>Ordering either page in the opposite direction changes the first pair.</summary>
    [Fact]
    public void KeepsOuterLimitWhenAnOrderingChangesDirection()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (from first in context.Customers.OrderBy(row => row.Id).Take(2)
                      from second in context.Orders.OrderBy(row => row.Id).Skip(2).Take(2)
                      orderby first.Id, second.Id descending
                      select new { Left = first.Id, Right = second.Id }).Take(1).ToQueryString();

        Assert.Contains("FETCH FIRST 1", sql);
        Assert.Contains("\"oe_position\" <= 4", sql);
    }

    /// <summary>A join predicate can disqualify the first possible pair.</summary>
    [Fact]
    public void KeepsTheFullInputsForFilteredPairs()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (from first in context.Customers.OrderBy(row => row.Id).Take(2)
                      from second in context.Orders.OrderBy(row => row.Id).Skip(2).Take(2)
                      where first.Id == second.CustomerId
                      orderby first.Id, second.Id
                      select new { Left = first.Id, Right = second.Id }).Take(1).ToQueryString();

        Assert.Contains("FETCH FIRST 1", sql);
        Assert.Contains("\"oe_position\" <= 4", sql);
    }

    /// <summary>An empty operand must never be widened to contain one row.</summary>
    [Fact]
    public void PreservesEmptyPages()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (from first in context.Customers.OrderBy(row => row.Id).Take(0)
                      from second in context.Orders.OrderBy(row => row.Id).Skip(2).Take(2)
                      orderby first.Id, second.Id
                      select new { Left = first.Id, Right = second.Id }).Take(1).ToQueryString();

        Assert.Contains("\"oe_position\" <= 0", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new ECommerceTestContext(options);
    }
}
