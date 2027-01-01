using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Checks that bulk updates match target rows without copying values from unrelated rows.</summary>
public sealed class OpenEdgeJoinedUpdateTests : ECommerceTestBase
{
    /// <summary>An empty independent source must leave the target values unchanged.</summary>
    [Theory]
    [InlineData(1, 2)]
    [InlineData(1000, 0)]
    public void CopiesOneSelectedValueOnlyWhenTheSourceExists(int sourceId, int expectedCount)
    {
        using ECommerceTestContext context = base.CreateContext();
        int affected = context.Customers.Where(customer => customer.Id == 2 || customer.Id == 3)
            .SelectMany(customer => context.Customers.Where(source => source.Id == sourceId),
                (customer, source) => new { Target = customer, Source = source })
            .ExecuteUpdate(setters => setters.SetProperty(pair => pair.Target.Age, pair => pair.Source.Age));

        int[] ages = context.Customers.Where(customer => customer.Id <= 3)
            .OrderBy(customer => customer.Id).Select(customer => customer.Age).ToArray();
        Assert.Equal(expectedCount, affected);
        Assert.Equal(expectedCount == 0 ? new[] { 30, 25, 35 } : new[] { 30, 30, 30 }, ages);
    }

    /// <summary>A correlated aggregate must be evaluated for each target, including an empty group.</summary>
    [Fact]
    public void AssignsCorrelatedOrderCounts()
    {
        using ECommerceTestContext context = base.CreateContext();
        int[] expected = Enumerable.Range(1, 10)
            .Select(id => context.Orders.Count(order => order.CustomerId == id)).ToArray();
        Assert.Contains(0, expected);
        Assert.Contains(expected, count => count > 0);

        int affected = context.Customers.ExecuteUpdate(setters => setters.SetProperty(
            customer => customer.Age, customer => context.Orders.Count(order => order.CustomerId == customer.Id)));

        int[] actual = context.Customers.OrderBy(customer => customer.Id).Select(customer => customer.Age).ToArray();
        Assert.Equal(10, affected);
        Assert.Equal(expected, actual);
    }

    /// <summary>The target may be between two other sources in the join sequence.</summary>
    [Fact]
    public void UpdatesOnlyMatchingRowsOfAnIntermediateTable()
    {
        using ECommerceTestContext context = base.CreateContext();
        int[] expected = context.OrderItems.Where(item => item.Id > 1 && item.Order.CustomerId <= 2)
            .Select(item => item.OrderId).Distinct().OrderBy(id => id).ToArray();
        Assert.NotEmpty(expected);

        int affected = (from customer in context.Customers
                        join order in context.Orders on customer.Id equals order.CustomerId
                        join item in context.OrderItems on order.Id equals item.OrderId
                        where customer.Id <= 2 && item.Id > 1
                        select new { Order = order, Item = item })
            .ExecuteUpdate(setters => setters.SetProperty(pair => pair.Order.Status, "Matched"));

        int[] actual = context.Orders.Where(order => order.Status == "Matched")
            .OrderBy(order => order.Id).Select(order => order.Id).ToArray();
        Assert.Equal(expected.Length, affected);
        Assert.Equal(expected, actual);
    }

    /// <summary>An ordered lateral page can be empty, or contain multiple rows for one target.</summary>
    [Fact]
    public void RequiredLateralPageUpdatesEachMatchingCustomerOnce()
    {
        using ECommerceTestContext context = base.CreateContext();
        int affected = context.Customers.Where(customer => customer.Id <= 3)
            .SelectMany(customer => context.Orders.Where(order => order.Id < customer.Id)
                .OrderBy(order => order.Id).Take(2), (customer, order) => new { Customer = customer, Order = order })
            .ExecuteUpdate(setters => setters.SetProperty(pair => pair.Customer.Age, pair => pair.Customer.Age + 1));

        int[] ages = context.Customers.Where(customer => customer.Id <= 3)
            .OrderBy(customer => customer.Id).Select(customer => customer.Age).ToArray();
        Assert.Equal(2, affected);
        Assert.Equal(new[] { 30, 26, 36 }, ages);
    }

    /// <summary>An optional empty page cannot exclude an otherwise eligible target.</summary>
    [Fact]
    public void OptionalLateralPageKeepsCustomersWithNoMatch()
    {
        using ECommerceTestContext context = base.CreateContext();
        int affected = context.Customers.Where(customer => customer.Id <= 3)
            .SelectMany(customer => context.Orders.Where(order => order.Id < customer.Id)
                .OrderBy(order => order.Id).Take(2).DefaultIfEmpty(), (customer, order) => new { Customer = customer, Order = order })
            .ExecuteUpdate(setters => setters.SetProperty(pair => pair.Customer.Age, pair => pair.Customer.Age + 1));

        int[] ages = context.Customers.Where(customer => customer.Id <= 3)
            .OrderBy(customer => customer.Id).Select(customer => customer.Age).ToArray();
        Assert.Equal(3, affected);
        Assert.Equal(new[] { 31, 26, 36 }, ages);
    }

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
