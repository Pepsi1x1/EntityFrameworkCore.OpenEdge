using System;
using System.Data.Common;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks the type and placement of SQL extrema without opening a database connection.</summary>
public sealed class OpenEdgeExtremumTests
{
    /// <summary>Each execution must fold all four bounds from its own parameter values.</summary>
    [Fact]
    public void RepeatedTakeUsesTheCurrentMinimum()
    {
        using ECommerceTestContext context = CreateContext();

        using DbCommand first = CreatePage(context, 9, 2, 8, 6);
        using DbCommand second = CreatePage(context, 9, 7, 8, 5);

        Assert.Contains("OFFSET 3 ROWS FETCH NEXT 2 ROWS ONLY", first.CommandText);
        Assert.Contains("OFFSET 3 ROWS FETCH NEXT 5 ROWS ONLY", second.CommandText);
        Assert.Empty(first.Parameters);
        Assert.Empty(second.Parameters);
    }

    /// <summary>FirstOrDefault combines its constant row limit with the captured Take count.</summary>
    [Fact]
    public void FirstFromLimitedNavigationUsesOneLiteralBound()
    {
        using ECommerceTestContext context = CreateContext();
        int count = 7;

        using DbCommand command = context.Customers
            .Select(customer => customer.Orders.OrderBy(order => order.Id)
                .Take(count).Select(order => order.Id).FirstOrDefault())
            .CreateDbCommand();

        Assert.Contains("FETCH FIRST 1 ROWS ONLY", command.CommandText);
        Assert.DoesNotContain("LEAST(", command.CommandText);
        Assert.Empty(command.Parameters);
    }

    /// <summary>Comparisons involving columns still evaluate on the server with positional parameters.</summary>
    [Fact]
    public void ColumnExtremaRemainSqlFunctions()
    {
        using ECommerceTestContext context = CreateContext();
        int lower = 4;
        int upper = 80;

        using DbCommand command = context.Customers
            .Where(customer => Math.Max(customer.Age, lower) < Math.Min(customer.Id, upper))
            .Select(customer => customer.Id)
            .CreateDbCommand();

        Assert.Contains("GREATEST(", command.CommandText);
        Assert.Contains("LEAST(", command.CommandText);
        Assert.Equal(2, command.Parameters.Count);
        Assert.Equal(lower, command.Parameters[0].Value);
        Assert.Equal(upper, command.Parameters[1].Value);
    }

    private static DbCommand CreatePage(ECommerceTestContext context, int first, int second, int third, int fourth)
        => context.Customers.OrderBy(customer => customer.Id).Skip(3)
            .Take(first).Take(second).Take(third).Take(fourth)
            .Select(customer => customer.Id)
            .CreateDbCommand();

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=ExtremumTests", "PUB")
            .Options;
        return new ECommerceTestContext(options);
    }
}
