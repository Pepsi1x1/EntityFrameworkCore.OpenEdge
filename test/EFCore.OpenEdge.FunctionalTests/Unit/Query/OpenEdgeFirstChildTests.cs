using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks row identity and empty collections when projecting or ordering by a first child.</summary>
public sealed class OpenEdgeFirstChildTests
{
    /// <summary>Separate scalar projections must select the same child, regardless of physical scan order.</summary>
    [Fact]
    public void ReadsUnorderedScalarsFromTheSameChild()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => new
        {
            FirstId = customer.Orders.Select(order => (int?)order.Id).FirstOrDefault(),
            FirstStatus = customer.Orders.Select(order => order.Status).FirstOrDefault()
        }).ToQueryString();

        Assert.Collection(sql.Split("ORDER BY").Skip(1),
            part => Assert.Matches("\"\\w+\"[.]\"Id\"\\s+FETCH FIRST 1", part),
            part => Assert.Matches("\"\\w+\"[.]\"Id\"\\s+FETCH FIRST 1", part));
    }

    /// <summary>An explicit child order remains authoritative, including its direction.</summary>
    [Fact]
    public void LeavesExplicitOrderIntact()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => customer.Orders.OrderByDescending(order => order.Id)
            .Select(order => order.Status).FirstOrDefault()).ToQueryString();

        Assert.Matches("ORDER BY \"\\w+\"[.]\"Id\" DESC\\s+FETCH FIRST 1", sql);
    }

    /// <summary>Descending order also reverses the empty collection bucket.</summary>
    [Theory]
    [InlineData(false, "ORDER BY 2, 3, \"c\".\"Id\"")]
    [InlineData(true, "ORDER BY 2 DESC, 3 DESC, \"c\".\"Id\"")]
    public void SortsEmptyCollectionsWithNullKeys(bool descending, string expected)
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (descending
            ? context.Customers.OrderByDescending(customer => customer.Orders.FirstOrDefault())
            : context.Customers.OrderBy(customer => customer.Orders.FirstOrDefault()))
            .Select(customer => customer.Id).ToQueryString();

        Assert.Contains("EXISTS", sql);
        Assert.Matches("(?s)EXISTS .*\"Id\" = \"\\w+\"[.]\"CustomerId\"", sql);
        Assert.Contains(expected, sql);
    }

    /// <summary>When the selected value itself can be null, row presence is insufficient.</summary>
    [Fact]
    public void DoesNotInferPresenceFromNullableColumn()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.OrderBy(customer => context.Customers
                .Where(other => other.Age == customer.Age).Select(other => other.City).FirstOrDefault())
            .Select(customer => customer.Id).ToQueryString();

        Assert.DoesNotContain("EXISTS", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new ECommerceTestContext(options);
    }
}
