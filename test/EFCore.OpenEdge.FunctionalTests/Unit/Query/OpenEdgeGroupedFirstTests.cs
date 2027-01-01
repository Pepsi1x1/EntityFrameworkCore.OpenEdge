using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks the cardinality and ordering of first-member lookups in grouped queries.</summary>
public sealed class OpenEdgeGroupedFirstTests
{
    /// <summary>The filter must apply to the newest row, without changing which row is first.</summary>
    [Fact]
    public void FiltersAnOrderedRepresentativeAfterRanking()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Orders.GroupBy(order => order.CustomerId)
            .Select(group => group.OrderByDescending(order => order.Id).First())
            .Where(order => order.Status == "Closed")
            .ToQueryString();

        Assert.DoesNotContain("HAVING", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Contains("\"CustomerId\" =", sql);
        Assert.Contains("\"Id\" >=", sql);
        Assert.Contains("\"Status\" = 'Closed'", sql);
    }

    /// <summary>A unique lookup can retain unmatched orders with a left join.</summary>
    [Fact]
    public void GroupsByTheValueOfASingleMatchingPrincipal()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Orders.GroupBy(order => context.Customers
                .Where(customer => customer.Id == order.CustomerId)
                .OrderBy(customer => customer.Id)
                .Select(customer => customer.City).FirstOrDefault())
            .Select(group => new { group.Key, Count = group.Count() })
            .ToQueryString();

        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("GROUP BY", sql);
        Assert.DoesNotContain("FETCH FIRST", sql);
    }

    /// <summary>Multiple customers can share an age, so an ordinary join would inflate counts.</summary>
    [Fact]
    public void RetainsTheLimitForANonUniqueLookup()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Orders.GroupBy(order => context.Customers
                .Where(customer => customer.Age == order.CustomerId)
                .OrderBy(customer => customer.Id)
                .Select(customer => customer.City).FirstOrDefault())
            .Select(group => new { group.Key, Count = group.Count() })
            .ToQueryString();

        Assert.DoesNotContain("LEFT JOIN", sql);
        Assert.Contains("FETCH FIRST", sql);
    }

    /// <summary>Every member of a composite group has the same status, including a null status.</summary>
    [Fact]
    public void RegroupsByOnePartOfTheOriginalKey()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Orders.GroupBy(order => new { order.CustomerId, order.Status })
            .Select(group => group.First().Status)
            .GroupBy(status => status)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToQueryString();

        Assert.DoesNotContain("FETCH FIRST", sql);
        Assert.Matches("\"Status\" AS \"(\\w+)\"(?s:.*)GROUP BY .*\"CustomerId\".*\"Status\"(?s:.*)GROUP BY \"\\w+\"[.]\"\\1\"", sql);
    }

    /// <summary>Testing that the first entity exists is redundant for a group from that same source.</summary>
    [Fact]
    public void RemovesAFirstMemberNullTestFromAnUnfilteredGroup()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Orders.GroupBy(order => order.Status)
            .Select(group => new { group.Key, Latest = group.OrderByDescending(order => order.Id).FirstOrDefault() })
            .Where(item => item.Latest != null)
            .ToQueryString();

        Assert.DoesNotContain("HAVING", sql);
        Assert.Contains("GROUP BY", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline")
            .Options;
        return new ECommerceTestContext(options);
    }
}
