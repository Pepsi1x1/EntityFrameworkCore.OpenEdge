using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies that filtering joined groups preserves their keys, counts and optional inputs.</summary>
public sealed class OpenEdgeGroupedHavingTests
{
    /// <summary>Both forms of exclusion must keep their original null semantics.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReusesProjectedConditionalMaximum(bool useBounds)
    {
        using ECommerceTestContext context = CreateContext();
        var groups = context.Orders.GroupBy(order => order.Customer.City)
            .Select(group => new
            {
                group.Key,
                Max = group.Max(order => order.Status != null ? (int?)order.Id : null)
            });
        string sql = useBounds
            ? groups.Where(row => row.Max < 2 || row.Max > 2).ToQueryString()
            : groups.Where(row => row.Max != 2).ToQueryString();

        Assert.DoesNotContain("HAVING", sql);
        Assert.Equal(1, sql.Split("MAX(CASE").Length - 1);
        Assert.Matches("(?s)INNER JOIN .*GROUP BY .*\"City\".*WHERE \"oe_groups\"[.]\"oe_value1\"", sql);
        Assert.Contains(useBounds
            ? "< 2 OR \"oe_groups\".\"oe_value1\" > 2"
            : "<> 2 OR \"oe_groups\".\"oe_value1\" IS NULL", sql);
    }

    /// <summary>Keep the additional optional join and both coalesces in the correlated aggregate.</summary>
    [Fact]
    public void FiltersEachCountUsingTheOriginalNullableGroupKey()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (from order in context.Orders
                      group order by order.Customer.City into orders
                      where (from other in context.Orders
                             join customer in context.Customers on other.CustomerId equals customer.Id into matches
                             from match in matches.DefaultIfEmpty()
                             where other.Customer.City == orders.Key
                             select ((int?)match.Id ?? 0) + ((int?)match.Id ?? 0)).Min() > 0
                      select orders.Count()).ToQueryString();

        Assert.DoesNotContain("HAVING", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Matches("(?s)GROUP BY .*\"City\".*WHERE \\(.*MIN\\(COALESCE\\(.*\\) \\+ COALESCE\\(.*LEFT JOIN", sql);
        Assert.Contains("\"oe_groups\".\"oe_value1\" IS NULL", sql);
        Assert.Equal(2, sql.Split("INNER JOIN").Length - 1);
    }

    /// <summary>One coalesced input still uses the unmodified nullable group-key comparison.</summary>
    [Fact]
    public void PreservesTheSingleCoalescedInput()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (from order in context.Orders
                      group order by order.Customer.City into orders
                      where (from customer in context.Customers
                             join other in context.Orders on customer.Id equals other.CustomerId into matches
                             from match in matches.DefaultIfEmpty()
                             where customer.City == orders.Key
                             select (int?)match.Id ?? 0).Min() > 0
                      select orders.Count()).ToQueryString();

        Assert.DoesNotContain("HAVING", sql);
        Assert.Contains("MIN(COALESCE(", sql);
        Assert.Contains("\"oe_groups\".\"oe_value1\" IS NULL", sql);
        Assert.Single(sql.Split("LEFT JOIN").Skip(1));
    }

    /// <summary>Partial rebinding must not leave an aggregate in the outer WHERE clause.</summary>
    [Fact]
    public void KeepsMixedHavingFiltersTogether()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.GroupBy(order => order.Customer.City)
            .Select(group => new
            {
                Peak = group.Max(order => order.Status != null ? (int?)order.Id : null),
                First = group.Min(order => order.Id)
            })
            .Where(row => row.Peak > 2 || row.First < 0).ToQueryString();

        Assert.Contains("HAVING MAX(CASE", sql);
        Assert.Contains("OR MIN(", sql);
        Assert.DoesNotContain("oe_groups", sql);
    }

    /// <summary>Additional predicates in a scalar query can introduce other correlations.</summary>
    [Fact]
    public void KeepsAnAdditionalChildFilterInScope()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.GroupBy(order => order.Customer.City)
            .Where(group => context.Customers.Where(customer => customer.City == group.Key && customer.Age > 40)
                .Min(customer => customer.Id) > 0)
            .Select(group => group.Count()).ToQueryString();

        Assert.Contains("HAVING", sql);
        Assert.Contains("\"Age\" > 40", sql);
        Assert.DoesNotContain("oe_groups", sql);
    }

    /// <summary>A simple aggregate predicate needs no outer select.</summary>
    [Fact]
    public void LeavesOrdinaryHavingIntact()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.GroupBy(order => order.Customer.City)
            .Where(group => group.Max(order => order.Id) > 2)
            .Select(group => new { group.Key, Max = group.Max(order => order.Id) }).ToQueryString();

        Assert.Contains("HAVING MAX(", sql);
        Assert.DoesNotContain("oe_groups", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new ECommerceTestContext(options);
    }
}
