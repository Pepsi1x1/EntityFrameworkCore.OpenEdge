using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies null equality, duplicate removal and operand boundaries for set difference.</summary>
public sealed class OpenEdgeExceptTests
{
    /// <summary>Two nulls must match even when the projected values are not entity keys.</summary>
    [Fact]
    public void ComparesNullableFieldsAndKeepsOneCopy()
    {
        using ECommerceTestContext context = CreateContext();
        IQueryable<string> first = context.Orders.Select(order => order.Status);
        IQueryable<string> removed = context.Orders.Where(order => order.Id > 5).Select(order => order.Status);
        string sql = first.Except(removed).ToQueryString();

        Assert.DoesNotContain("EXCEPT", sql);
        Assert.Contains("UNION ALL", sql);
        Assert.Contains("GROUP BY \"oe_rows\".\"Status\"", sql);
        Assert.Contains("HAVING MAX(\"oe_rows\".\"oe_side\") = 0", sql);
        Assert.Contains("\"Id\" > 5", sql);
    }

    /// <summary>Filtering a nested difference must not remove a limit from its operands.</summary>
    [Fact]
    public void PreservesTheNestedRightOperand()
    {
        using ECommerceTestContext context = CreateContext();
        IQueryable<int> keys = context.Orders.Select(order => order.Id);
        IQueryable<int> page = keys.OrderBy(id => id).Take(5);
        string sql = keys.Except(page.Except(keys.Where(id => id > 2))).ToQueryString();

        Assert.DoesNotContain("EXCEPT", sql);
        Assert.Equal(2, sql.Split("HAVING MAX").Length - 1);
        Assert.Contains("FETCH FIRST 5 ROWS ONLY", sql);
        Assert.Contains("\"Id\" > 2", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new ECommerceTestContext(options);
    }
}
