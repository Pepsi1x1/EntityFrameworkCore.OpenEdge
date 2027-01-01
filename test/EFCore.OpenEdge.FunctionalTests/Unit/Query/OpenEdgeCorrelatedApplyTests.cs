using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies unpaged collections retain their parent scope when translated to ordinary joins.</summary>
public sealed class OpenEdgeCorrelatedApplyTests
{
    /// <summary>An absent collection must null the parent's projected name along with the child's key.</summary>
    [Fact]
    public void GuardsParentProjectionWhenTheCollectionIsEmpty()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.Select(order => new
        {
            order.Id,
            Siblings = order.Customer.Orders.Where(child => child.Id > 5)
                .Select(child => new { ChildId = child.Id, ParentName = order.Customer.Name }).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("1 AS \"ParentName\"", sql);
        Assert.Matches("\"ParentName\" IS NOT NULL THEN \"\\w+\"[.]\"Name\"", sql);
        Assert.Contains("\"Id\" > 5", sql);
    }

    /// <summary>Identical statuses on unrelated customers must not contribute to the same total.</summary>
    [Fact]
    public void PartitionsGroupedCollectionByTheJoinedCustomer()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.Select(order => new
        {
            order.Id,
            Totals = order.Customer.Orders.GroupBy(child => child.Status)
                .Select(group => new { group.Key, Count = group.Count() }).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Matches("GROUP BY \"\\w+\"[.]\"Status\", \"\\w+\"[.]\"CustomerId\"", sql);
        Assert.Contains("COUNT(*)", sql);
    }

    /// <summary>A key-constrained Any finds at most one order and cannot duplicate the customer.</summary>
    [Fact]
    public void JoinsAnExistenceLookupBoundByTheEntirePrimaryKey()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.Select(order => new
        {
            order.Id,
            Names = context.Customers.Where(customer => customer.Orders.Any(child => child.Id == order.Id))
                .Select(customer => customer.Name).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("CROSS JOIN", sql);
        Assert.Matches("\"Id\" = \"\\w+\"[.]\"CustomerId\"", sql);
        Assert.DoesNotContain("EXISTS", sql);
    }

    /// <summary>A nonunique order status cannot be turned into a join without first removing duplicates.</summary>
    [Fact]
    public void PreservesExistenceWhenSeveralOrdersCouldMatch()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.Select(order => new
        {
            order.Id,
            Names = context.Customers.Where(customer => customer.Orders.Any(child => child.Status == order.Status))
                .Select(customer => customer.Name).ToList()
        }).ToQueryString();

        Assert.Contains("EXISTS", sql);
        Assert.DoesNotContain("CROSS JOIN", sql);
    }

    /// <summary>A local navigation join must remain available to both sides of a correlated disjunction.</summary>
    [Fact]
    public void JoinsAFilteredCollectionWithAJoinedNavigation()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.SelectMany(parent => context.OrderItems
                .Where(item => item.Order.CustomerId == parent.Id * 2 || item.Order.Status.Length == item.Id)
                .DefaultIfEmpty(),
            (parent, item) => new { ParentId = parent.Id, ItemId = (int?)item.Id })
            .ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("INNER JOIN", sql);
        Assert.Contains(" OR LENGTH(", sql);
        Assert.Contains("\"Id\" * 2", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline")
            .Options;
        return new ECommerceTestContext(options);
    }
}
