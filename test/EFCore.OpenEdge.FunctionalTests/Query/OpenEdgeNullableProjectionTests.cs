using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query;

/// <summary>Verifies how the driver returns and sorts nullable projected values.</summary>
public sealed class OpenEdgeNullableProjectionTests : ECommerceTestBase
{
    /// <summary>SQL CASE without an ELSE must preserve null, false and true.</summary>
    [Fact]
    public void KeepsAllThreeBooleanValues()
    {
        using ECommerceTestContext context = base.CreateContext();
        bool?[] values = context.Customers.Where(customer => customer.Id <= 3)
            .OrderBy(customer => customer.Id)
            .Select(customer => customer.Id == 2 ? (bool?)null : customer.IsActive)
            .ToArray();

        Assert.Equal(new bool?[] { true, null, false }, values);
    }

    /// <summary>Lifted NOT and OR keep unknown values while equality to false returns a definite Boolean.</summary>
    [Fact]
    public void ProjectsLiftedOperatorsOnOptionalRows()
    {
        using ECommerceTestContext context = base.CreateContext();
        IQueryable<bool?> flags = from customer in context.Customers
                                  where customer.Id <= 4
                                  join match in context.Customers.Where(other => other.Id == 1 || other.Id == 3)
                                      on customer.Id equals match.Id into matches
                                  from match in matches.DefaultIfEmpty()
                                  orderby customer.Id
                                  select (bool?)match.IsActive;

        Assert.Equal(new bool?[] { false, null, true, null }, flags.Select(flag => !flag).ToArray());
        Assert.Equal(new bool?[] { true, null, true, null }, flags.Select(flag => flag | (flag == false)).ToArray());
        Assert.Equal(new[] { false, false, true, false }, flags.Select(flag => flag == false).ToArray());
    }

    /// <summary>A missing right row sorts before existing rows only when ascending.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrdersNullableKeysInBothDirections(bool descending)
    {
        using ECommerceTestContext context = base.CreateContext();
        IQueryable<SortRow> rows =
            from customer in context.Customers
            where customer.Id <= 4
            join match in context.Customers.Where(other => other.Id <= 2)
                on customer.Id equals match.Id into matches
            from match in matches.DefaultIfEmpty()
            select new SortRow { Id = customer.Id, Key = match.Id };

        int[] ids = (descending ? rows.OrderByDescending(row => row.Key) : rows.OrderBy(row => row.Key))
            .ThenBy(row => row.Id)
            .Select(row => row.Id)
            .ToArray();

        Assert.Equal(descending ? new[] { 2, 1, 3, 4 } : new[] { 3, 4, 1, 2 }, ids);
    }

    private sealed class SortRow
    {
        public int Id { get; init; }

        public int? Key { get; init; }
    }
}
