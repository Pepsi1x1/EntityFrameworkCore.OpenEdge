using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks grouping, null equality and type conversion in distinct aggregate projections.</summary>
public sealed class OpenEdgeDistinctAggregateTests
{
    /// <summary>Two counts can share an input set while the sum needs its own.</summary>
    [Fact]
    public void SharesOnlyIdenticalDistinctInputs()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Orders.Where(order => order.Id > 2)
            .GroupBy(order => order.Status)
            .Select(group => new
            {
                group.Key,
                Customers = group.Select(order => order.CustomerId).Distinct().Count(),
                LongCount = group.Select(order => order.CustomerId).Distinct().LongCount(),
                Amounts = group.Select(order => order.TotalAmount).Distinct().Sum(),
                Orders = group.Count()
            }).ToQueryString();

        Assert.DoesNotContain("DISTINCT", sql);
        Assert.Equal(2, sql.Split("INNER JOIN").Length - 1);
        Assert.Equal(3, sql.Split("\"Id\" > 2").Length - 1);
        Assert.Contains("\"Status\" IS NULL AND", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Contains("SUM(", sql);
    }

    /// <summary>Every order key remains unique after exact conversion for an average.</summary>
    [Fact]
    public void AvoidsGroupingAnAlreadyUniqueInput()
    {
        using ECommerceTestContext context = CreateContext();

        string sql = context.Orders.GroupBy(order => order.CustomerId)
            .Select(group => group.Select(order => order.Id).Distinct().Average())
            .ToQueryString();

        Assert.DoesNotContain("DISTINCT", sql);
        Assert.DoesNotContain("JOIN", sql);
        Assert.Contains("AVG(CAST(", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline")
            .Options;
        return new ECommerceTestContext(options);
    }
}
