using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks the original page boundaries when a later sort or join can change the rows.</summary>
public sealed class OpenEdgeComposedPageTests
{
    /// <summary>Last reverses the order only after selecting the original page.</summary>
    [Theory]
    [InlineData(true, "> 20")]
    [InlineData(false, "<= 20")]
    public void ReversesOnlyTheRowsWithinThePage(bool skip, string bound)
    {
        using ECommerceTestContext context = CreateContext();
        IOrderedQueryable<Customer> ordered = context.Customers.OrderBy(customer => customer.Id);
        string sql = (skip ? ordered.Skip(20) : ordered.Take(20)).Reverse().Take(1).ToQueryString();

        Assert.DoesNotContain("OFFSET", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" <= \"\\w+\"[.]\"Id\"", sql);
        Assert.Contains("\"oe_position\" " + bound, sql);
        Assert.Matches("ORDER BY \"\\w+\"[.]\"Id\" DESC\\s+FETCH FIRST 1 ROWS ONLY", sql);
    }

    /// <summary>Reapplying the same ordering needs no extra ranking query.</summary>
    [Fact]
    public void PreservesRepeatedSort()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.OrderBy(customer => customer.Id).Take(20)
            .OrderBy(customer => customer.Id).ToQueryString();

        Assert.DoesNotContain("oe_rank_", sql);
        Assert.Contains("FETCH FIRST 20", sql);
    }

    /// <summary>Only the original inner filter can affect which keys belong to the page.</summary>
    [Fact]
    public void RanksFilteredInnerInputBeforeJoining()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (
            from customer in context.Customers
            join order in context.Orders.Where(order => order.Id > 1).OrderBy(order => order.Id).Take(5)
                on customer.Id equals order.CustomerId
            where order.CustomerId == 7
            select new { customer.Name, order.Id }).ToQueryString();

        Assert.DoesNotContain("FETCH", sql);
        Assert.Matches("(?s)INNER JOIN .*\"oe_rank_\\w+\"[.]\"Id\" > 1", sql);
        Assert.Matches("(?s)\"oe_position\" <= 5.* ON .*WHERE .*\"CustomerId\" = 7", sql);
    }

    /// <summary>Customers without a qualifying row still survive a left join.</summary>
    [Fact]
    public void PreservesNullExtendedRowsInLeftJoin()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (
            from customer in context.Customers
            join order in context.Orders.OrderByDescending(order => order.Id).Skip(2).Reverse()
                on customer.Id equals order.CustomerId into orders
            from order in orders.DefaultIfEmpty()
            select new { Customer = customer.Id, Order = (int?)order.Id }).ToQueryString();

        Assert.DoesNotContain("OFFSET", sql);
        Assert.Matches("(?s)LEFT JOIN .*\"oe_rank_\\w+\"[.]\"Id\" >= \"\\w+\"[.]\"Id\"", sql);
        Assert.Matches("(?s)\"oe_position\" > 2.* ON .*\"CustomerId\"", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new ECommerceTestContext(options);
    }
}
