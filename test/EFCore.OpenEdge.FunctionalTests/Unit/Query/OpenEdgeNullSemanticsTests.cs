using System;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks SQL generation for predicates and projections with nullable inputs.</summary>
public sealed class OpenEdgeNullSemanticsTests
{
    /// <summary>The pattern can be wider than the value matched, with or without an escape clause.</summary>
    [Fact]
    public void ColumnPatternsKeepTheirOwnWidthAndEscapeCharacter()
    {
        using ECommerceTestContext context = CreateContext();

        string positive = context.Customers
            .Where(customer => EF.Functions.Like(customer.City, customer.Name))
            .Select(customer => customer.Id)
            .ToQueryString();
        string negative = context.Customers
            .Where(customer => !EF.Functions.Like(customer.City, customer.Name, "\\"))
            .Select(customer => customer.Id)
            .ToQueryString();

        Assert.Contains(" LIKE CAST(", positive);
        Assert.Contains("\"Name\" AS VARCHAR(100))", positive);
        Assert.DoesNotContain(" ESCAPE ", positive);
        Assert.Contains(" NOT LIKE CAST(", negative);
        Assert.Contains("\"Name\" AS VARCHAR(100)) ESCAPE '\\'", negative);
    }

    /// <summary>A typed NULL must remain in both sets to preserve SQL's unknown result on a miss.</summary>
    [Fact]
    public void RelationalMembershipWithNullUsesTypedRowsForBothPredicates()
    {
        using ECommerceTestContext context = CreateContext(relationalNulls: true);

        string positive = context.Customers
            .Where(customer => new int?[] { 1, null, 2, 3 }.Contains(customer.Age))
            .Select(customer => customer.Id)
            .ToQueryString();
        string negative = context.Customers
            .Where(customer => !new int?[] { 1, null, 2, 3 }.Contains(customer.Age))
            .Select(customer => customer.Id)
            .ToQueryString();

        const string ROWS = "SELECT 1 FROM SYSPROGRESS.SYSCALCTABLE" +
            " UNION ALL SELECT CAST(NULL AS INTEGER) FROM SYSPROGRESS.SYSCALCTABLE" +
            " UNION ALL SELECT 2 FROM SYSPROGRESS.SYSCALCTABLE" +
            " UNION ALL SELECT 3 FROM SYSPROGRESS.SYSCALCTABLE";
        Assert.Contains($"\"Age\" IN ({ROWS})", positive, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"\"Age\" NOT IN ({ROWS})", negative, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Ordinary compensated membership keeps EF's IS NULL branch and compact list.</summary>
    [Fact]
    public void CompensatedMembershipRetainsEfNullChecks()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Customers
            .Where(customer => new[] { "A", null, "B" }.Contains(customer.City))
            .Select(customer => customer.Id)
            .ToQueryString();

        Assert.Contains(" IN ('A', 'B')", sql);
        Assert.Contains("\"City\" IS NULL", sql);
        Assert.DoesNotContain("UNION ALL", sql);
    }

    /// <summary>A required BIT projected by an empty subquery is still a nullable scalar.</summary>
    [Fact]
    public void NullableBooleanSubqueryPreservesAnAbsentRow()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Orders
            .Select(order => context.Customers
                .Where(customer => customer.Id == order.CustomerId)
                .OrderBy(customer => customer.Id)
                .Select(customer => (bool?)customer.IsActive)
                .FirstOrDefault())
            .ToQueryString();

        Assert.Matches(@"CAST\(\(\s*SELECT", sql);
        Assert.Contains(") AS INT)", sql);
    }

    private static ECommerceTestContext CreateContext(bool relationalNulls = false)
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=NullSemanticsTests", "PUB")
            .ConfigureOpenEdge(provider => provider.UseRelationalNulls(relationalNulls))
            .Options;
        return new ECommerceTestContext(options);
    }
}
