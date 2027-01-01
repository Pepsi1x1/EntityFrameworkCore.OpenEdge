using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks correlated membership predicates without redundant scalar subqueries.</summary>
public sealed class OpenEdgePredicateMembershipTests
{
    /// <summary>The same query must reevaluate which branch is accepted on each execution.</summary>
    [Fact]
    public void RebindsExistenceMembershipAtExecution()
    {
        using ECommerceTestContext context = CreateContext();
        int[] numbers = [1, -1];
        IQueryable<int> ids = context.Customers
            .Where(customer => numbers.Contains(customer.Orders.Any() ? 1 : 0))
            .Select(customer => customer.Id);

        string positive = ids.ToQueryString();
        Assert.Contains("WHERE EXISTS", positive);
        Assert.DoesNotContain("SYSCALCTABLE", positive);
        Assert.Contains("\"CustomerId\"", positive);

        numbers = [0, 0];
        string negative = ids.ToQueryString();
        Assert.Contains("WHERE NOT EXISTS", negative);
        Assert.DoesNotContain("SYSCALCTABLE", negative);

        numbers = [0, 1];
        Assert.Contains("WHERE 1 = 1", ids.ToQueryString());
        numbers = [2, 3];
        Assert.Contains("WHERE 1 = 0", ids.ToQueryString());
    }

    /// <summary>Non-Boolean branch values and a negated test must keep their polarity.</summary>
    [Fact]
    public void RecognizesOtherIntegerBranches()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers
            .Where(customer => new[] { 7, 12 }.Contains(!customer.Orders.Any() ? 7 : 9))
            .Select(customer => customer.Id).ToQueryString();

        Assert.Contains("WHERE NOT EXISTS", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>SQL NULL in a list does not imply either false or true on a miss.</summary>
    [Fact]
    public void PreservesRelationalNullMembership()
    {
        using ECommerceTestContext context = CreateContext(relationalNulls: true);
        string sql = context.Customers
            .Where(customer => !new int?[] { null, 2 }.Contains(customer.Orders.Any() ? 7 : 9))
            .Select(customer => customer.Id).ToQueryString();

        Assert.Contains("NOT IN", sql);
        Assert.Contains("NULL", sql);
    }

    /// <summary>A nullable projection with no equal row satisfies a negated membership test.</summary>
    [Fact]
    public void MatchesTheNullableValueInTheCorrelatedSource()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers
            .Where(customer => customer.Orders.Select(order => order.Status).Distinct().All(status => status != "late"))
            .Select(customer => customer.Id).ToQueryString();

        Assert.Contains("NOT EXISTS", sql);
        Assert.Contains("\"Status\" = 'late'", sql);
        Assert.Contains("\"CustomerId\"", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>A parameterized membership test uses the existing binding inside the equality.</summary>
    [Fact]
    public void KeepsTheLookupParameterBound()
    {
        using ECommerceTestContext context = CreateContext();
        string name = "pending";
        IQueryable<Customer> customers = context.Customers;
        string sql = customers.Select(customer => new
        {
            customer.Id,
            Values = context.Orders.Where(order => order.CustomerId == customer.Id)
                .Select(order => order.Status).AsEnumerable()
        }).Where(row => !row.Values.Contains(name)).ToQueryString();

        Assert.Contains("NOT EXISTS", sql);
        Assert.Contains("\"Status\" = ?", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>A missing optional order contributes a null status that can match a null item.</summary>
    [Fact]
    public void SplitsNullMembershipAcrossAnOptionalJoin()
    {
        using ECommerceTestContext context = CreateContext();
        IQueryable<string> statuses = from customer in context.Customers
                                      from order in customer.Orders.DefaultIfEmpty()
                                      select order.Status;
        string sql = context.Orders.Select(order => statuses.Contains(order.Status)).ToQueryString();

        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("\"Status\" IS NULL", sql);
        Assert.Equal(2, sql.Split("EXISTS (").Length - 1);
    }

    /// <summary>Membership observes the parent constraint without needing to deduplicate entities first.</summary>
    [Fact]
    public void KeepsTheCorrelationInScopeForDistinctMembers()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers
            .Where(customer => customer.Orders.Distinct().Select(order => order.Id).Contains(6))
            .ToQueryString();

        Assert.DoesNotContain("DISTINCT", sql);
        Assert.Contains("6 IN (", sql);
        Assert.Contains("\"CustomerId\"", sql);
    }

    /// <summary>Paging after deduplication changes which values can match.</summary>
    [Fact]
    public void KeepsTheDistinctPageForMembership()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers
            .Where(customer => customer.Orders.Distinct().OrderBy(order => order.Id)
                .Take(2).Select(order => order.Id).Contains(6))
            .ToQueryString();

        Assert.Contains("DISTINCT", sql);
        Assert.Contains("FETCH FIRST 2", sql);
    }

    private static ECommerceTestContext CreateContext(bool relationalNulls = false)
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline", "PUB")
            .ConfigureOpenEdge(provider => provider.UseRelationalNulls(relationalNulls))
            .Options;
        return new ECommerceTestContext(options);
    }
}
