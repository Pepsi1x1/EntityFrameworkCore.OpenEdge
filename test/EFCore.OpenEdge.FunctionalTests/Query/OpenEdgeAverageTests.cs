using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Checks the SQL return types and precision of floating-point averages.</summary>
public sealed class OpenEdgeAverageTests : ECommerceTestBase
{
    /// <summary>CASE with floating-point constants must materialize as a double.</summary>
    [Fact]
    public void AveragesFloatingPointConditionalValues()
    {
        using ECommerceTestContext context = base.CreateContext();
        string[] cities = ["New York", "Boston"];

        double average = context.Customers.Average(customer => cities.Contains(customer.City) ? 1.0 : 0.0);

        Assert.Equal(0.3, average, precision: 10);
    }

    /// <summary>Converting a nested average to decimal must not round intermediate values to two decimal places.</summary>
    [Fact]
    public void PreservesFractionalChildAverages()
    {
        using ECommerceTestContext context = base.CreateContext();

        decimal average = context.Orders.Average(order =>
            (decimal)order.OrderItems.Average(item => item.ProductId * item.ProductId));

        decimal expected = (14m / 3m + 20.5m + 25m + 26m + 49m) / 5m;
        Assert.Equal(expected, average, precision: 10);
    }
}
