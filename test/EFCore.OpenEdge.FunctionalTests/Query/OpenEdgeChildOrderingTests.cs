using System;
using System.Linq;
using System.Linq.Expressions;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Verifies OpenEdge can order a parent page by a value from its first matching child.</summary>
public sealed class OpenEdgeChildOrderingTests : ECommerceTestBase
{
    /// <summary>Correlated first and last keys must match their own customer.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void JoinsOnFirstChildKey(bool ascending)
    {
        using ECommerceTestContext context = base.CreateContext();
        int[] expected = context.Orders.ToArray().GroupBy(order => order.CustomerId)
            .Select(group => ascending ? group.Min(order => order.Id) : group.Max(order => order.Id))
            .OrderBy(id => id)
            .ToArray();

        Expression<Func<Customer, int?>> firstKey = ascending
            ? customer => customer.Orders.OrderBy(child => child.Id).Select(child => (int?)child.Id).FirstOrDefault()
            : customer => customer.Orders.OrderByDescending(child => child.Id).Select(child => (int?)child.Id).FirstOrDefault();
        IQueryable<int> query = context.Orders.Join(
            context.Customers, order => (int?)order.Id, firstKey, (order, customer) => order.Id);
        string sql = query.ToQueryString();
        Assert.Contains(ascending ? "MIN(" : "MAX(", sql);
        Assert.DoesNotContain("FETCH FIRST", sql);
        Assert.Equal(expected, query.OrderBy(id => id).ToArray());
    }

    /// <summary>Ordering by the most expensive item's product identifier must preserve the full included collection.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectsParentPageUsingTheFirstChildAndIncludesAllItems(bool split)
    {
        using ECommerceTestContext context = base.CreateContext();
        IQueryable<Order> orders = context.Orders;
        if (split)
        {
            orders = orders.AsSplitQuery();
        }

        Order[] selected = orders.Include(order => order.OrderItems)
            .OrderBy(order => order.OrderItems.OrderByDescending(item => item.UnitPrice)
                .Select(item => (int?)item.ProductId)
                .FirstOrDefault())
            .ThenBy(order => order.Id)
            .Take(2)
            .ToArray();

        Assert.Equal(new[] { 1, 2 }, selected.Select(order => order.Id));
        Assert.Equal(new[] { 1, 2, 3 }, selected[0].OrderItems.Select(item => item.Id).OrderBy(id => id));
        Assert.Equal(new[] { 4, 5 }, selected[1].OrderItems.Select(item => item.Id).OrderBy(id => id));
    }
}
