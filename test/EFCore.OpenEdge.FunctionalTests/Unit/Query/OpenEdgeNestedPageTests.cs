using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks correlation and cardinality when parent and child queries have independent paging.</summary>
public sealed class OpenEdgeNestedPageTests
{
    /// <summary>A correlated length range must limit children independently for each parent.</summary>
    [Fact]
    public void CountsThroughTheCurrentKeyForLengthRanges()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (from customer in context.Customers
                      from order in context.Orders.Where(order => customer.Name.Length >= order.Status.Length)
                          .OrderBy(order => customer.Name).ThenBy(order => order.Id).Take(2).DefaultIfEmpty()
                      select new { customer.Id, Order = (int?)order.Id }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.DoesNotContain("FETCH FIRST", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Contains("LENGTH(", sql);
        Assert.Contains("<= 2", sql);
    }

    /// <summary>The foreign key for an expanded reference can be absent from the requested result.</summary>
    [Fact]
    public void CarriesAKeyThroughAProjectionAfterTakingTheFirstChild()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.OrderBy(customer => customer.Id).Take(1)
            .Select(customer => new
            {
                customer.Id,
                Descriptions = customer.Orders.OrderBy(order => order.OrderDate).Take(1)
                    .Select(order => order.Customer.Name == order.Status ? "matched" : "missing").ToList()
            }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("oe_position", sql);
        Assert.Contains("CASE", sql);
        Assert.Contains("oe_key", sql);
    }

    /// <summary>The required product belongs to the selected item, while the order must survive an empty item page.</summary>
    [Fact]
    public void PagesChildrenBeforeJoiningRequiredReference()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Orders.OrderBy(order => order.Id).Take(3)
            .Select(order => new
            {
                order.Id,
                Items = order.OrderItems.OrderBy(item => item.Id).Skip(1).Take(2)
                    .Select(item => new { item.Id, item.OrderId, item.ProductId, item.Product })
            })
            .ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("FETCH FIRST 3 ROWS ONLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("INNER JOIN", sql);
        Assert.Contains("\"oe_position\" > 1", sql);
        Assert.Contains("\"oe_position\" <= 3", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"OrderId\" = \"\\w+\"[.]\"OrderId\"", sql);
    }

    /// <summary>The parent offset stays outside the page that limits orders before their items expand.</summary>
    [Fact]
    public void PreservesParentOffsetAndChildFilter()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Customers
            .Include(customer => customer.Orders.Where(order => order.Id > 1).OrderBy(order => order.Id).Take(2))
            .ThenInclude(order => order.OrderItems)
            .OrderBy(customer => customer.Id).Skip(2).Take(3)
            .ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("OFFSET 2 ROWS FETCH NEXT 3 ROWS ONLY", sql);
        Assert.Contains("\"oe_position\" <= 2", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" > 1", sql);
        Assert.Matches("\"Id\" = \"\\w+\"[.]\"CustomerId\"", sql);
    }

    /// <summary>The first ordering selects the skipped row and the final ordering sorts the remaining children.</summary>
    [Fact]
    public void KeepsThePageOrderingSeparateFromTheCollectionOrdering()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Customers
            .Include(customer => customer.Orders.OrderBy(order => order.Id).Skip(1)
                .OrderByDescending(order => order.OrderDate))
            .ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("\"oe_position\" > 1", sql);
        Assert.Contains("\"OrderDate\" DESC", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"CustomerId\" = \"\\w+\"[.]\"CustomerId\"", sql);
    }

    /// <summary>Optional dependents can order by a guarded key when the page requires the same presence check.</summary>
    [Fact]
    public void PreservesTheGuardOfAnOptionalOrderingKey()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Customers
            .Include(customer => customer.Orders.Where(order => order.Status != null)
                .OrderBy(order => order.Status != null ? order.Id : (int?)null).Take(2))
            .ThenInclude(order => order.OrderItems)
            .OrderBy(customer => customer.Id).Take(3)
            .ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("\"oe_position\" <= 2", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"Status\" IS NOT NULL", sql);
    }

    /// <summary>A second condition on the parent cannot be dropped when ranking rows by foreign key.</summary>
    [Fact]
    public void DeclinesPageWithResidualOuterPredicate()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Orders.OrderBy(order => order.Id).Take(3)
            .Select(order => new
            {
                order.Id,
                Items = order.OrderItems.Where(item => item.Quantity > order.Id)
                    .OrderBy(item => item.Id).Take(2)
                    .Select(item => new { item.Id, item.OrderId, item.ProductId, item.Product })
            })
            .ToQueryString();

        Assert.DoesNotContain("\"oe_position\"", sql);
        Assert.Matches("\"Quantity\" > \"\\w+\"[.]\"Id\"", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline")
            .Options;
        return new ECommerceTestContext(options);
    }
}
