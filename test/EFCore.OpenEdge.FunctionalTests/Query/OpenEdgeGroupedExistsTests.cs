using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Checks grouped existence when the input has several groups or no qualifying groups.</summary>
public sealed class OpenEdgeGroupedExistsTests : ECommerceTestBase
{
    /// <summary>Any must return a single Boolean even when many groups qualify.</summary>
    [Fact]
    public void AnyCountsOnlyQualifyingGroups()
    {
        using ECommerceTestContext context = base.CreateContext();

        bool any = context.Orders.GroupBy(order => order.CustomerId).Any();
        bool multiple = context.Orders.GroupBy(order => order.CustomerId).Any(group => group.Count() > 1);
        bool empty = context.Orders.Where(order => order.Id < 0).GroupBy(order => order.CustomerId).Any();

        Assert.True(any);
        Assert.False(multiple);
        Assert.False(empty);
    }

    /// <summary>All must preserve the negated HAVING predicate and the empty result.</summary>
    [Fact]
    public void AllChecksTheKeysAndAggregateResults()
    {
        using ECommerceTestContext context = base.CreateContext();

        bool oneKey = context.Orders.GroupBy(order => order.CustomerId).All(group => group.Key == 1);
        bool positive = context.Orders.GroupBy(order => order.CustomerId)
            .Select(group => group.Sum(order => order.Id)).All(total => total > 0);
        bool empty = context.Orders.Where(order => order.Id < 0).GroupBy(order => order.CustomerId)
            .All(group => group.Count() > 1);

        Assert.False(oneKey);
        Assert.True(positive);
        Assert.True(empty);
    }
}
