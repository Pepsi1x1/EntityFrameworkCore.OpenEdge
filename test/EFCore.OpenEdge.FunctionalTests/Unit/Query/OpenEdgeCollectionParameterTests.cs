using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies collection parameter handling for OpenEdge's positional ODBC bindings.</summary>
public sealed class OpenEdgeCollectionParameterTests
{
    /// <summary>Values remain bound even when a query explicitly requests collection parameterization.</summary>
    [Fact]
    public void BindsMembershipValues()
    {
        using ECommerceTestContext context = CreateContext();
        int[] ids = [41237, 51238];
        string sql = context.Orders.Where(order => EF.Parameter(ids).Contains(order.Id)).ToQueryString();

        Assert.Contains("IN (?, ?)", sql);
        Assert.DoesNotContain("IN (41237", sql);
    }

    /// <summary>Empty inputs have no matches and must not produce an empty IN list.</summary>
    [Fact]
    public void EmptyCollectionRejectsAllRows()
    {
        using ECommerceTestContext context = CreateContext();
        int[] ids = [];
        string sql = context.Orders.Where(order => EF.Parameter(ids).Contains(order.Id)).ToQueryString();

        Assert.DoesNotContain("IN ()", sql);
        Assert.Contains("WHERE", sql);
    }

    /// <summary>An explicit constant collection still uses literal values.</summary>
    [Fact]
    public void HonorsExplicitConstants()
    {
        using ECommerceTestContext context = CreateContext();
        int[] ids = [41237, 51238];
        string sql = context.Orders.Where(order => EF.Constant(ids).Contains(order.Id)).ToQueryString();

        Assert.Contains("IN (41237, 51238)", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new ECommerceTestContext(options);
    }
}
