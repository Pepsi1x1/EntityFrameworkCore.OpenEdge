using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Checks materialization of filtered child pages fetched by a separate SQL statement.</summary>
public sealed class OpenEdgeSplitPageTests : ECommerceTestBase
{
    /// <summary>Reference joins must not duplicate children or discard parents with empty child pages.</summary>
    [Fact]
    public void PagesChildrenIndependentlyForEachOrder()
    {
        using ECommerceTestContext context = base.CreateContext();

        Order[] orders = context.Orders
            .Include(order => order.OrderItems.OrderBy(item => item.Id).Skip(1).Take(1))
            .ThenInclude(item => item.Product)
            .OrderBy(order => order.Id).Take(3)
            .AsSplitQuery()
            .ToArray();

        Assert.Equal(new[] { 1, 2, 3 }, orders.Select(order => order.Id));
        OrderItem first = Assert.Single(orders[0].OrderItems);
        OrderItem second = Assert.Single(orders[1].OrderItems);
        Assert.Equal(2, first.Id);
        Assert.Equal(2, first.Product.Id);
        Assert.Equal(5, second.Id);
        Assert.Equal(5, second.Product.Id);
        Assert.Empty(orders[2].OrderItems);
    }

    /// <summary>The split child query must rank the filtered parent rows before skipping in descending order.</summary>
    [Fact]
    public void PreservesParentFilterAndDescendingOffsetBeforeJoiningTheChildPage()
    {
        using ECommerceTestContext context = base.CreateContext();

        Order[] orders = context.Orders.Where(order => order.Id <= 4)
            .Include(order => order.OrderItems.OrderByDescending(item => item.Id).Skip(1).Take(1))
            .ThenInclude(item => item.Product)
            .OrderByDescending(order => order.Id).Skip(1).Take(2)
            .AsSplitQuery()
            .ToArray();

        Assert.Equal(new[] { 3, 2 }, orders.Select(order => order.Id));
        Assert.Empty(orders[0].OrderItems);
        OrderItem selected = Assert.Single(orders[1].OrderItems);
        Assert.Equal(4, selected.Id);
        Assert.Equal(4, selected.Product.Id);
    }

    /// <summary>An unordered Take still limits the number of children in each filtered collection.</summary>
    [Fact]
    public void LimitsEachUnorderedChildCollection()
    {
        using ECommerceTestContext context = base.CreateContext();

        Order[] orders = context.Orders
            .Include(order => order.OrderItems.Where(item => item.Id < 6).Take(1))
            .ThenInclude(item => item.Product)
            .OrderBy(order => order.Id).Take(3)
            .AsSplitQuery()
            .ToArray();

        Assert.Equal(new[] { 1, 2, 3 }, orders.Select(order => order.Id));
        OrderItem first = Assert.Single(orders[0].OrderItems);
        OrderItem second = Assert.Single(orders[1].OrderItems);
        Assert.InRange(first.Id, 1, 3);
        Assert.InRange(second.Id, 4, 5);
        Assert.Empty(orders[2].OrderItems);
    }
}
