using System;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Executes row comparisons against the seeded customers.</summary>
public sealed class OpenEdgeRowComparisonTests : ECommerceTestBase
{
    /// <summary>A cached predicate reads the current values of a captured row on each execution.</summary>
    [Fact]
    public void RebindsAnonymousKeyFields()
    {
        using ECommerceTestContext context = base.CreateContext();
        string city = "New York";
        int age = 30;
        IQueryable<int> identifiers = context.Customers
            .Where(customer => new { customer.City, customer.Age } == new { City = city, Age = age })
            .Select(customer => customer.Id);

        Assert.Equal(1, identifiers.Single());
        age = 28;
        Assert.Equal(4, identifiers.Single());
        city = "Chicago";
        Assert.Empty(identifiers);
    }

    /// <summary>Both comparisons respect the absence of the row object and reuse the original query.</summary>
    [Fact]
    public void MissingTupleDoesNotMatchAConstructedRow()
    {
        using ECommerceTestContext context = base.CreateContext();
        Tuple<string, int> key = Tuple.Create("New York", 30);
        IQueryable<Customer> matches = context.Customers.Where(customer => Tuple.Create(customer.City, customer.Age) == key);
        IQueryable<Customer> others = context.Customers.Where(customer => Tuple.Create(customer.City, customer.Age) != key);
        int count = context.Customers.Count();

        Assert.Equal(1, matches.Single().Id);
        Assert.Equal(count - 1, others.Count());
        key = null;
        Assert.Empty(matches);
        Assert.Equal(count, others.Count());
    }
}
