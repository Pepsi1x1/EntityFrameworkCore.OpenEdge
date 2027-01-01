using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Checks how numeric ToString handles missing or null values in SQL updates.</summary>
public sealed class OpenEdgeScalarAssignmentTests : ECommerceTestBase
{
    /// <summary>The latest order supplies its year and a customer without orders gets an empty string.</summary>
    [Fact]
    public void LatestOrderYearUsesEmptyStringForMissingOrder()
    {
        using ECommerceTestContext context = base.CreateContext();
        int affected = context.Customers.Where(customer => customer.Id <= 3)
            .Select(customer => new
            {
                Customer = customer,
                LastOrder = customer.Orders.OrderByDescending(order => order.OrderDate).FirstOrDefault()
            })
            .ExecuteUpdate(setters => setters.SetProperty(row => row.Customer.City,
                row => row.LastOrder.OrderDate.Value.Year.ToString()));

        string[] cities = context.Customers.Where(customer => customer.Id <= 3)
            .OrderBy(customer => customer.Id).Select(customer => customer.City).ToArray();
        Assert.Equal(3, affected);
        // TestDataSeeder declares City and Status as fixed-width CHARACTER(50).
        string[] expected = ["2024", "2024", string.Empty];
        Assert.Equal(expected.Select(city => city.PadRight(50)), cities);
    }

    /// <summary>A SQL NULL in an existing row has the same empty-string conversion as a missing value.</summary>
    [Fact]
    public void NullableNumberToStringUsesEmptyStringForNull()
    {
        using ECommerceTestContext context = base.CreateContext();
        int affected = context.Orders.Where(order => order.Id <= 2)
            .ExecuteUpdate(setters => setters.SetProperty(order => order.Status,
                order => (order.Id == 1 ? (int?)null : order.Id).ToString()));

        string[] statuses = context.Orders.Where(order => order.Id <= 2)
            .OrderBy(order => order.Id).Select(order => order.Status).ToArray();
        Assert.Equal(2, affected);
        string[] expected = [string.Empty, "2"];
        Assert.Equal(expected.Select(status => status.PadRight(50)), statuses);
    }
}
