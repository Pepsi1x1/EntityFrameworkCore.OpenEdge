using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Checks that bulk updates match target rows without copying values from unrelated rows.</summary>
public sealed class OpenEdgeJoinedUpdateTests : ECommerceTestBase
{
    /// <summary>A setter can apply a scalar function to a target column after filtering via a related entity.</summary>
    [Fact]
    public void JoinedUpdateCanApplyFunctionsToTargetColumns()
    {
        using ECommerceTestContext context = base.CreateContext();

        int affected = context.Orders.Where(order => order.Customer.Id <= 2 && order.Customer.IsActive)
            .ExecuteUpdate(setters => setters.SetProperty(order => order.Status, order => order.Status.ToUpper()));

        string[] statuses = context.Orders.OrderBy(order => order.Id).Select(order => order.Status).ToArray();
        Assert.Equal(2, affected);
        // TestDataSeeder declares Status as CHARACTER(50). Check its exact stored width as well as case.
        string[] expected = ["COMPLETED", "SHIPPED", "Processing", "Completed", "Shipped"];
        Assert.Equal(expected.Select(status => status.PadRight(50)), statuses);
    }

    /// <summary>Both relationships and the target filter must match the same order item.</summary>
    [Fact]
    public void InnerJoinsPreserveEveryPredicate()
    {
        using ECommerceTestContext context = base.CreateContext();

        int affected = context.OrderItems
            .Where(item => item.Id > 1 && item.Product.InStock && item.Order.Status == "Completed")
            .ExecuteUpdate(setters => setters.SetProperty(item => item.Quantity, item => item.Quantity + 2));

        int[] quantities = context.OrderItems.OrderBy(item => item.Id).Select(item => item.Quantity).ToArray();
        Assert.Equal(3, affected);
        Assert.Equal(new[] { 1, 3, 1, 1, 1, 1, 3, 3, 1 }, quantities);
    }

    /// <summary>An empty cross join changes nothing and duplicate source matches update each target once.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    public void CrossJoinPreservesSourceExistenceAndTargetCardinality(int maximumOrderId, int expectedCount)
    {
        using ECommerceTestContext context = base.CreateContext();

        int affected = context.Customers.Where(customer => customer.Id <= 2)
            .SelectMany(customer => context.Orders.Where(order => order.Id <= maximumOrderId),
                (customer, order) => new { Customer = customer, Order = order })
            .ExecuteUpdate(setters => setters.SetProperty(pair => pair.Customer.Age, pair => pair.Customer.Age + 1));

        int[] ages = context.Customers.OrderBy(customer => customer.Id).Select(customer => customer.Age).ToArray();
        int increment = expectedCount == 0 ? 0 : 1;
        Assert.Equal(expectedCount, affected);
        // TestDataSeeder inserts age 32 for customer 6 and age 29 for customer 8.
        Assert.Equal(new[] { 30 + increment, 25 + increment, 35, 28, 40, 32, 45, 29, 55, 27 }, ages);
    }
}
