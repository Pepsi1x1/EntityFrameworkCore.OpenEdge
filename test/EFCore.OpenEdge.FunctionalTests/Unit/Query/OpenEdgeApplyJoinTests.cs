using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks how paged sources interact with additional collection joins.</summary>
public sealed class OpenEdgeApplyJoinTests
{
    /// <summary>A filtered cross join must not synthesize a row on the empty side of a page.</summary>
    [Fact]
    public void CrossApplyUsesAnInnerJoinAndRetainsTheCollectionJoin()
    {
        using ECommerceTestContext context = CreateContext();

        IQueryable<Customer> query =
            from customer in context.Customers.Include(customer => customer.Orders)
            from order in context.Orders.Where(order => order.CustomerId == customer.Id)
                .OrderBy(order => customer.Id).Take(5)
            where customer.Id <= 3
            select customer;
        string sql = query.ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("INNER JOIN", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("\"oe_position\" <= 5", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"CustomerId\" = \"\\w+\"[.]\"CustomerId\"", sql);
        Assert.Matches("\"Id\" = \"\\w+\"[.]\"oe_key0\"", sql);
    }

    /// <summary>DefaultIfEmpty must keep customers without orders even when a later join expands orders.</summary>
    [Fact]
    public void OuterApplyKeepsBothJoinsOptional()
    {
        using ECommerceTestContext context = CreateContext();

        IQueryable<Customer> query =
            from customer in context.Customers.Include(customer => customer.Orders)
            from order in context.Orders.Where(order => order.CustomerId == customer.Id)
                .OrderBy(order => customer.Id).Take(2).DefaultIfEmpty()
            where customer.Id <= 3
            select customer;
        string sql = query.ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.DoesNotContain("INNER JOIN", sql);
        Assert.Contains("\"oe_position\" <= 2", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Matches("\"Id\" = \"\\w+\"[.]\"oe_key0\"", sql);
    }

    /// <summary>A non-equality correlation cannot be used to partition child rows by foreign key.</summary>
    [Fact]
    public void NonEqualityPageRetainsItsOuterFilter()
    {
        using ECommerceTestContext context = CreateContext();

        IQueryable<Customer> query =
            from customer in context.Customers.Include(customer => customer.Orders)
            from order in context.Orders.Where(order => order.CustomerId != customer.Id)
                .OrderBy(order => customer.Id).Take(2).DefaultIfEmpty()
            select customer;
        string sql = query.ToQueryString();

        Assert.DoesNotContain("\"oe_position\"", sql);
        Assert.Matches("\"CustomerId\" <> \"\\w+\"[.]\"Id\"", sql);
        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("FETCH FIRST 2 ROWS ONLY", sql);
        Assert.DoesNotContain("IS NOT NULL", sql);
    }

    /// <summary>An inner collection must exclude an unmatched parent after limiting each child's key set.</summary>
    [Fact]
    public void FiltersOutUnmatchedParentsAfterPagingAnExclusion()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (from customer in context.Customers
                      from order in context.Orders.Where(order => order.CustomerId != customer.Id)
                          .OrderByDescending(order => order.Id).Take(3)
                      select new { Customer = customer.Id, Order = order.Id }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Matches("\"Id\" IN \\(\\s*SELECT", sql);
        Assert.Matches("\"Id\" DESC\\s+FETCH FIRST 3 ROWS ONLY", sql);
        Assert.Matches("WHERE \"\\w+\"[.]\"Id\" IS NOT NULL", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline")
            .Options;
        return new ECommerceTestContext(options);
    }
}
