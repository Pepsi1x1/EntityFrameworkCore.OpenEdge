using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks paging boundaries when an outer query filters or combines a subquery.</summary>
public sealed class OpenEdgeBoundedSubqueryTests
{
    /// <summary>The outer condition cannot change which rows qualify for the page.</summary>
    [Fact]
    public void RanksFilteredPageBeforeApplyingOuterPredicate()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Where(customer => customer.Age > 21)
            .OrderBy(customer => customer.Id).Skip(2).Take(5)
            .Where(customer => customer.City == "Berlin")
            .ToQueryString();

        Assert.DoesNotContain("FETCH", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"Age\" > 21", sql);
        Assert.Contains("\"oe_position\" > 2", sql);
        Assert.Contains("\"oe_position\" <= 7", sql);
        Assert.Matches("(?s)\"oe_position\" <= 7.*?WHERE .*?\"City\" = 'Berlin'", sql);
    }

    /// <summary>Each side of the Cartesian product keeps its own independent order and limit.</summary>
    [Fact]
    public void RestrictsBothSidesOfCrossJoin()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (
            from customer in context.Customers.OrderBy(customer => customer.Id).Take(3)
            from order in context.Orders.OrderByDescending(order => order.Id).Take(5)
            where customer.Id == order.CustomerId
            select new { Customer = customer.Id, Order = order.Id }).ToQueryString();

        Assert.DoesNotContain("FETCH", sql);
        Assert.Matches("(?s)\"oe_position\" <= 3.*CROSS JOIN.*\"oe_position\" <= 5", sql);
        Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" >= \"\\w+\"[.]\"Id\"", sql);
    }

    /// <summary>Membership is checked only after the independently ordered source has been restricted.</summary>
    [Fact]
    public void AppliesMembershipToTheSelectedKeys()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.Where(order => context.Customers
                .OrderBy(customer => customer.Id).Take(4).Select(customer => customer.Id)
                .Contains(order.CustomerId))
            .ToQueryString();

        Assert.DoesNotContain("FETCH", sql);
        Assert.Matches("(?s)\"CustomerId\" IN .*\"oe_position\" <= 4", sql);
    }

    /// <summary>Ties on a non-key column cannot be resolved by assuming an unstated key order.</summary>
    [Fact]
    public void LeavesAmbiguousPageOrderUnchanged()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.OrderBy(customer => customer.Age).Take(3)
            .Where(customer => customer.Id > 7).ToQueryString();

        Assert.Contains("FETCH FIRST 3", sql);
        Assert.DoesNotContain("oe_rank_", sql);
    }

    /// <summary>Each outer customer sees its own count, including customers with no orders.</summary>
    [Fact]
    public void CountsCorrelatedRowsBeforeTestingOffset()
    {
        using ECommerceTestContext context = CreateContext();
        int skip = 3;
        string sql = context.Customers.Where(customer => !customer.Orders
            .OrderBy(order => order.Id).Skip(skip).Any()).ToQueryString();

        Assert.DoesNotContain("OFFSET", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Matches("\"Id\" = \"\\w+\"[.]\"CustomerId\"", sql);
        Assert.Contains("COALESCE", sql);
        Assert.Contains(" 3", sql);
    }

    /// <summary>Any over DefaultIfEmpty has a guaranteed row even for an empty input.</summary>
    [Fact]
    public void RecognizesUnfilteredDefaultRow()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => context.Orders
            .Where(order => order.Id < 0).Select(order => order.Id).DefaultIfEmpty().Any()).ToQueryString();

        Assert.DoesNotContain("EXISTS", sql);
        Assert.DoesNotContain("LEFT JOIN", sql);
        Assert.DoesNotContain("< 0", sql);
    }

    /// <summary>A subsequent filter can still eliminate the synthetic row.</summary>
    [Fact]
    public void PreservesFilteredDefaultRow()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => context.Orders
            .Where(order => order.Id < 0).Select(order => order.Id).DefaultIfEmpty().Any(id => id > 0)).ToQueryString();

        Assert.Contains("EXISTS", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("\"Id\" < 0", sql);
    }

    /// <summary>A nullable cast of a required column yields null only for an empty query.</summary>
    [Fact]
    public void ChecksPresenceOfRequiredScalar()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Where(customer => customer.Orders
            .Select(order => (int?)order.Id).FirstOrDefault() == null).ToQueryString();

        Assert.Contains("NOT EXISTS", sql);
        Assert.DoesNotContain("FETCH", sql);
    }

    /// <summary>A present row can contain a null city unless an inner predicate excludes nulls.</summary>
    [Fact]
    public void DoesNotConfuseNullableValueWithMissingRow()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Where(customer => context.Customers
            .Where(other => other.Id > customer.Id)
            .OrderBy(other => other.Id).Select(other => other.City).FirstOrDefault() == null).ToQueryString();

        Assert.Contains("FETCH FIRST 1", sql);
        Assert.Contains("IS NULL", sql);
        Assert.DoesNotContain("NOT EXISTS", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new ECommerceTestContext(options);
    }
}
