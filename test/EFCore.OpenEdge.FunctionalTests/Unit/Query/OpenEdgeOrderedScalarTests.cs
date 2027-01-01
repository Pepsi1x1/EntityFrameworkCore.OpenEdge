using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks correlated first-child ordering keys inside a limited parent query.</summary>
public sealed class OpenEdgeOrderedScalarTests
{
    /// <summary>The child predicate, null order and primary key all participate in selecting the first value.</summary>
    [Fact]
    public void RanksOnlyFilteredChildrenBeforePagingTheParent()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Include(customer => customer.Orders)
            .OrderByDescending(customer => customer.Orders.Where(order => order.Id > 1)
                .OrderByDescending(order => order.Status)
                .Select(order => order.Status)
                .FirstOrDefault())
            .ThenBy(customer => customer.Id)
            .Take(2)
            .ToQueryString();

        Assert.Matches("SELECT COUNT\\(\\*\\)\\s+FROM ", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" > 1", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"CustomerId\" = \"\\w+\"[.]\"CustomerId\"", sql);
        Assert.Matches("\"(?!oe_rank_)\\w+\"[.]\"Status\" IS NULL AND \"oe_rank_\\w+\"[.]\"Status\" IS NOT NULL", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"Status\" IS NULL AND \"\\w+\"[.]\"Status\" IS NULL", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" <= \"\\w+\"[.]\"Id\"", sql);
        Assert.DoesNotContain("FETCH FIRST 1 ROWS ONLY", sql);
        Assert.Matches("ORDER BY [0-9]+ DESC, \"\\w+\"[.]\"Id\"\\s+FETCH FIRST 2 ROWS ONLY", sql);
    }

    /// <summary>A dependent filter involving the parent cannot be copied into an independent rank.</summary>
    [Fact]
    public void RetainsNonEqualityOuterFilters()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Include(customer => customer.Orders)
            .OrderBy(customer => customer.Orders.Where(order => order.Id > customer.Age)
                .OrderBy(order => order.Id)
                .Select(order => order.Status)
                .FirstOrDefault())
            .Take(2)
            .ToQueryString();

        Assert.DoesNotContain("oe_rank_", sql);
        Assert.Matches("\"Id\" > \"\\w+\"[.]\"Age\"", sql);
        Assert.Contains("FETCH FIRST 1 ROWS ONLY", sql);
    }

    /// <summary>A parent-dependent index selects one row from the filtered child partition.</summary>
    [Fact]
    public void ConvertsTheParentIndexToAOneBasedRank()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Where(customer => customer.Orders
            .Where(order => order.Id > 1)
            .OrderBy(order => order.Id)
            .Select(order => order.Status)
            .ElementAt(customer.Id) == "Paid").ToQueryString();

        Assert.DoesNotContain("OFFSET", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" > 1", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"CustomerId\" = \"\\w+\"[.]\"CustomerId\"", sql);
        Assert.Matches("CAST\\(\"\\w+\"[.]\"Id\" AS (?i:bigint)\\) \\+ 1", sql);
    }

    /// <summary>A missing independent first row must still match a null city.</summary>
    [Fact]
    public void EvaluatesIndependentJoinedFirstRowOnceForNullableEquality()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Where(customer => customer.City ==
                context.Orders.OrderBy(order => order.Id).Select(order => order.Customer.City).FirstOrDefault())
            .Select(customer => customer.Id).ToQueryString();

        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("INNER JOIN", sql);
        Assert.Equal(1, sql.Split("FETCH FIRST 1 ROWS ONLY").Length - 1);
        Assert.Contains("\"oe_first\".\"oe_value\" IS NULL", sql);
        Assert.Contains("\"City\" IS NULL", sql);
    }

    /// <summary>A filtered first row that depends on the outer customer cannot be shared.</summary>
    [Fact]
    public void KeepsCorrelatedFirstRowInsideItsCustomerScope()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Where(customer => customer.City ==
                context.Orders.Where(order => order.CustomerId == customer.Id)
                    .OrderBy(order => order.Id).Select(order => order.Customer.City).FirstOrDefault())
            .Select(customer => customer.Id).ToQueryString();

        Assert.DoesNotContain("\"oe_first\"", sql);
        Assert.Contains("\"CustomerId\"", sql);
        Assert.Contains("FETCH FIRST 1 ROWS ONLY", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline")
            .Options;
        return new ECommerceTestContext(options);
    }
}
