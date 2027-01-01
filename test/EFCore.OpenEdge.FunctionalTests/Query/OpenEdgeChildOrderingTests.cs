using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Verifies OpenEdge can order a parent page by a value from its first matching child.</summary>
public sealed class OpenEdgeChildOrderingTests : ECommerceTestBase
{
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
