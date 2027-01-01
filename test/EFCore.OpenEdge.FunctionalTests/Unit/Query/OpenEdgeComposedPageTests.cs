using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks the original page boundaries when a later sort or join can change the rows.</summary>
public sealed class OpenEdgeComposedPageTests
{
    /// <summary>A left join cannot change which rows belong to an independently ordered page.</summary>
    [Fact]
    public void RanksAnIndependentRightPageBeforeJoiningItsParent()
    {
        using ECommerceTestContext context = CreateContext();
        IQueryable<Customer> page = (from customer in context.Customers
                                     from order in customer.Orders.DefaultIfEmpty()
                                     orderby order.Status
                                     select customer).Skip(2).Take(3);
        string sql = (from source in context.Orders
                      join customer in page on source.CustomerId equals customer.Id into matches
                      from match in matches.DefaultIfEmpty()
                      select new { source.Id, match.Name }).ToQueryString();

        Assert.DoesNotContain("FETCH FIRST", sql);
        Assert.DoesNotContain("OFFSET", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("\"oe_position\" > 2", sql);
        Assert.Contains("\"oe_position\" <= 5", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"Status\"", sql);
    }

    /// <summary>Each independent page keeps its filter, sort and limits before the grouped join.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GroupsAfterSelectingBothOrderedPages(bool customersFirst)
    {
        using ECommerceTestContext context = CreateContext();
        IQueryable<Customer> customers = context.Customers.Where(customer => customer.Id != 4 && customer.Id != 7)
            .OrderBy(customer => customer.City).Skip(10).Take(50);
        IQueryable<Order> orders = context.Orders.Where(order => order.Id < 400).OrderBy(order => order.OrderDate).Take(100);
        string sql = customersFirst
            ? (from customer in customers
               join order in orders on customer.Id equals order.CustomerId
               where order.Id > 300
               group order by order.CustomerId into grouped
               select new { grouped.Key, Average = grouped.Average(order => order.Id) }).ToQueryString()
            : (from order in orders
               join customer in customers on order.CustomerId equals customer.Id
               group order by customer.Id into grouped
               select new { grouped.Key, Average = grouped.Average(order => order.Id) }).ToQueryString();

        Assert.DoesNotContain("FETCH", sql);
        Assert.DoesNotContain("OFFSET", sql);
        Assert.DoesNotContain("ROW_NUMBER", sql);
        Assert.Contains("\"oe_position\" > 10", sql);
        Assert.Contains("\"oe_position\" <= 60", sql);
        Assert.Contains("\"oe_position\" <= 100", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" NOT IN \\(4, 7\\)", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" < 400", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"City\" < ", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"OrderDate\" < ", sql);
        Assert.Contains("GROUP BY", sql);
        if (customersFirst)
        {
            Assert.Matches("(?s)\"oe_position\" <= 100.* ON .*WHERE .*\"Id\" > 300.*GROUP BY", sql);
        }
    }

    /// <summary>A nonunique sort on an ordinary page keeps the user's original ordering without extra keys.</summary>
    [Fact]
    public void DoesNotChangeNonGroupedOrSinglePageOrdering()
    {
        using ECommerceTestContext context = CreateContext();
        IQueryable<Customer> customers = context.Customers.OrderBy(customer => customer.City).Skip(10).Take(50);
        IQueryable<Order> orders = context.Orders.OrderBy(order => order.OrderDate).Take(100);
        string joined = (from customer in customers
                         join order in orders on customer.Id equals order.CustomerId
                         select new { Customer = customer.Id, Order = order.Id }).ToQueryString();
        string grouped = (from customer in context.Customers
                          join order in orders on customer.Id equals order.CustomerId
                          group order by order.CustomerId into items
                          select new { items.Key, Count = items.Count() }).ToQueryString();

        Assert.DoesNotContain("oe_rank_", joined);
        Assert.Contains("OFFSET 10", joined);
        Assert.DoesNotContain("oe_rank_", grouped);
        Assert.Contains("FETCH FIRST 100", grouped);
    }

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
