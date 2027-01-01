using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Checks joins through a grouped entity's first member.</summary>
public sealed class OpenEdgeGroupedKeyTests : ECommerceTestBase
{
    /// <summary>The first order in a customer group belongs to the customer identified by its grouping key.</summary>
    [Fact]
    public void FiltersTheFirstOrderByItsCustomersCity()
    {
        using ECommerceTestContext context = base.CreateContext();

        Order[] orders = context.Orders.GroupBy(order => order.CustomerId)
            .Select(group => group.OrderBy(order => order.Id).First())
            .Where(order => order.Customer.City == "New York")
            .ToArray();

        Assert.Equal(new[] { 1, 3 }, orders.Select(order => order.Id).OrderBy(id => id));
    }
}
