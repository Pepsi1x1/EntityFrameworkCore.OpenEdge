using System.Collections.Generic;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Checks independent collection projections, including joins that consume the collection's keys.</summary>
public sealed class OpenEdgeIndependentCollectionTests : ECommerceTestBase
{
    /// <summary>Every parent sees both selected orders and all items joined through those order identifiers.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesSubsequentCollectionJoins(bool split)
    {
        using ECommerceTestContext context = base.CreateContext();
        IQueryable<Customer> customers = context.Customers.AsNoTracking();
        if (split)
        {
            customers = customers.AsSplitQuery();
        }

        List<Order>[] collections = customers.Where(customer => customer.Id < 3).OrderBy(customer => customer.Id)
            .Select(customer => context.Orders.Include(order => order.OrderItems).Where(order => order.Id <= 2).ToList())
            .ToArray();

        Assert.Collection(collections, VerifyOrders, VerifyOrders);
    }

    /// <summary>An empty independent collection must not cause the parent rows to disappear.</summary>
    [Fact]
    public void EmptyChildQueryPreservesEachParent()
    {
        using ECommerceTestContext context = base.CreateContext();

        List<Order>[] collections = context.Customers.Where(customer => customer.Id < 3).OrderBy(customer => customer.Id)
            .Select(customer => context.Orders.Where(order => order.Id < 0).ToList())
            .ToArray();

        Assert.Collection(collections, Assert.Empty, Assert.Empty);
    }

    private static void VerifyOrders(List<Order> orders)
    {
        Order[] ordered = orders.OrderBy(order => order.Id).ToArray();
        Assert.Equal(new[] { 1, 2 }, ordered.Select(order => order.Id));
        Assert.Equal(new[] { 1, 2, 3 }, ordered[0].OrderItems.Select(item => item.Id).OrderBy(id => id));
        Assert.Equal(new[] { 4, 5 }, ordered[1].OrderItems.Select(item => item.Id).OrderBy(id => id));
    }
}
