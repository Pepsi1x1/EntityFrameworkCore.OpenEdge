using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Checks aggregate composition across independently grouped child rows.</summary>
public sealed class OpenEdgeNestedAggregateTests : ECommerceTestBase
{
    /// <summary>SUM and COUNT produce zero for parents without any matching children.</summary>
    [Fact]
    public void IncludesEmptyGroupsInTheAverage()
    {
        using ECommerceTestContext context = base.CreateContext();

        double average = context.Customers.Average(customer => customer.Orders.Sum(order => order.Id));
        double filteredCount = context.Customers.Average(customer => customer.Orders.Count(order => order.Id > 2));

        Assert.Equal(1.5, average, precision: 6);
        Assert.Equal(0.3, filteredCount, precision: 6);
    }

    /// <summary>Keep the per-order addition outside the item sum, even for an empty item set.</summary>
    [Fact]
    public void PreservesArithmeticAndChildFiltersAtEachLevel()
    {
        using ECommerceTestContext context = base.CreateContext();

        int total = context.Customers.Where(customer => customer.Id < 10)
            .Sum(customer => customer.Orders.Sum(order =>
                5 + order.OrderItems.Where(item => item.ProductId > 3).Sum(item => item.ProductId)));

        // Four orders contribute 5 each. Their filtered item totals are 0, 9, 5, 10.
        Assert.Equal(44, total);
    }

    /// <summary>Nullable MIN must yield null for a missing group, so the outer AVG ignores it.</summary>
    [Fact]
    public void PreservesNullForAnEmptyMinimum()
    {
        using ECommerceTestContext context = base.CreateContext();

        double? average = context.Customers.Average(customer => customer.Orders.Min(order => (int?)order.Id));

        Assert.Equal(3.0, average);
    }

    /// <summary>An uncorrelated aggregate contributes its result exactly once per parent row.</summary>
    [Fact]
    public void RepeatsAnIndependentCountForEachParent()
    {
        using ECommerceTestContext context = base.CreateContext();

        int total = context.Customers.Sum(customer => context.Orders.Count(order => order.Id > 2));

        Assert.Equal(30, total);
    }

    /// <summary>Empty groups sort by the zero returned by SUM, including before a page limit.</summary>
    [Fact]
    public void OrdersByTheSumOfAnEmptyCollection()
    {
        using ECommerceTestContext context = base.CreateContext();

        Customer[] ordered = context.Customers.Where(customer => customer.Id <= 3)
            .OrderBy(customer => customer.Orders.Sum(order => order.Id))
            .Take(2)
            .ToArray();

        Assert.Equal(new[] { 3, 1 }, ordered.Select(customer => customer.Id));
    }

    /// <summary>Ordering a scalar's candidates by their own child aggregates must preserve both limits.</summary>
    [Fact]
    public void OrdersCandidatesInsideAPagedScalar()
    {
        using ECommerceTestContext context = base.CreateContext();

        Customer selected = context.Customers.OrderBy(customer => customer.Id).Take(2)
            .OrderByDescending(customer => context.Orders.Where(order => order.CustomerId <= customer.Id)
                .OrderByDescending(order => 5 + order.OrderItems.Sum(item => item.ProductId))
                .Select(order => order.Id)
                .FirstOrDefault())
            .First();

        Assert.Equal(2, selected.Id);
    }
}
