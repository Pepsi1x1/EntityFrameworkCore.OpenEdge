using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies unpaged collections retain their parent scope when translated to ordinary joins.</summary>
public sealed class OpenEdgeCorrelatedApplyTests
{
    /// <summary>An absent collection must null the parent's projected name along with the child's key.</summary>
    [Fact]
    public void GuardsParentProjectionWhenTheCollectionIsEmpty()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.Select(order => new
        {
            order.Id,
            Siblings = order.Customer.Orders.Where(child => child.Id > 5)
                .Select(child => new { ChildId = child.Id, ParentName = order.Customer.Name }).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("1 AS \"ParentName\"", sql);
        Assert.Matches("\"ParentName\" IS NOT NULL THEN \"\\w+\"[.]\"Name\"", sql);
        Assert.Contains("\"Id\" > 5", sql);
    }

    /// <summary>A collection filter over a value list must not discard parents with no matching orders.</summary>
    [Fact]
    public void KeepsLocalListFilterInsideTheOptionalCollection()
    {
        using ECommerceTestContext context = CreateContext();
        int[] ids = [2, 5, 8];
        string sql = context.Orders.Select(order => order.CustomerId).Distinct().Select(customer => new
        {
            Customer = customer,
            Orders = context.Orders.Where(order => order.CustomerId == customer && ids.Contains(order.Id))
                .Select(order => new { Parent = customer, Child = order.Id }).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("SELECT DISTINCT", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Matches(@"(?s)WHERE ""\w+""\.""Id"" IN \(.+?\).*?\) AS ""\w+"" ON ", sql);
        Assert.Matches(@"""Parent"" IS NOT NULL THEN ""\w+""\.""CustomerId""", sql);
    }

    /// <summary>Identical statuses on unrelated customers must not contribute to the same total.</summary>
    [Fact]
    public void PartitionsGroupedCollectionByTheJoinedCustomer()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.Select(order => new
        {
            order.Id,
            Totals = order.Customer.Orders.GroupBy(child => child.Status)
                .Select(group => new { group.Key, Count = group.Count() }).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Matches("GROUP BY \"\\w+\"[.]\"Status\", \"\\w+\"[.]\"CustomerId\"", sql);
        Assert.Contains("COUNT(*)", sql);
    }

    /// <summary>A computed grouping key needs the customer key on both sides of the derived table.</summary>
    [Fact]
    public void GroupsComputedValuesWithinEachCustomer()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => new
        {
            customer.Id,
            Totals = customer.Orders.GroupBy(order => order.Status.Length)
                .Select(group => new { group.Key, Count = group.Count() }).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("LENGTH(", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Matches(@"GROUP BY [^\r\n]+, ""\w+""\.""oe_join_\d+""", sql);
    }

    /// <summary>Customers buying the same product must have independent distinct sets.</summary>
    [Fact]
    public void PartitionsDistinctProductsByCustomer()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => new
        {
            customer.Id,
            Products = customer.Orders.SelectMany(order => order.OrderItems)
                .Select(item => item.ProductId).Distinct().ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Matches(@"SELECT DISTINCT ""\w+""\.""ProductId"", ""\w+""\.""CustomerId""", sql);
    }

    /// <summary>Adding a varying key to DISTINCT would produce repeated values for a single customer.</summary>
    [Fact]
    public void DoesNotPartitionDistinctOnARange()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => new
        {
            customer.Id,
            Statuses = context.Orders.Where(order => order.CustomerId < customer.Id)
                .Select(order => order.Status).Distinct().ToList()
        }).ToQueryString();

        Assert.Contains("SELECT DISTINCT", sql);
        Assert.DoesNotContain("\"oe_join_", sql);
    }

    /// <summary>A key-constrained Any finds at most one order and cannot duplicate the customer.</summary>
    [Fact]
    public void JoinsAnExistenceLookupBoundByTheEntirePrimaryKey()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.Select(order => new
        {
            order.Id,
            Names = context.Customers.Where(customer => customer.Orders.Any(child => child.Id == order.Id))
                .Select(customer => customer.Name).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("CROSS JOIN", sql);
        Assert.Matches("\"Id\" = \"\\w+\"[.]\"CustomerId\"", sql);
        Assert.DoesNotContain("EXISTS", sql);
    }

    /// <summary>A nonunique order status cannot be turned into a join without first removing duplicates.</summary>
    [Fact]
    public void PreservesExistenceWhenSeveralOrdersCouldMatch()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.Select(order => new
        {
            order.Id,
            Names = context.Customers.Where(customer => customer.Orders.Any(child => child.Status == order.Status))
                .Select(customer => customer.Name).ToList()
        }).ToQueryString();

        Assert.Contains("EXISTS", sql);
        Assert.DoesNotContain("CROSS JOIN", sql);
    }

    /// <summary>A local navigation join must remain available to both sides of a correlated disjunction.</summary>
    [Fact]
    public void JoinsAFilteredCollectionWithAJoinedNavigation()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Orders.SelectMany(parent => context.OrderItems
                .Where(item => item.Order.CustomerId == parent.Id * 2 || item.Order.Status.Length == item.Id)
                .DefaultIfEmpty(),
            (parent, item) => new { ParentId = parent.Id, ItemId = (int?)item.Id })
            .ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("INNER JOIN", sql);
        Assert.Contains(" OR LENGTH(", sql);
        Assert.Contains("\"Id\" * 2", sql);
    }

    /// <summary>Repeated values in the membership subquery must not duplicate child rows.</summary>
    [Fact]
    public void EvaluatesParentMembershipOutsideTheCollection()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = (from parent in context.Customers
                      from item in context.OrderItems.Where(item =>
                          context.Orders.Select(order => order.CustomerId).Contains(parent.Id))
                      select new { Parent = parent.Id, Item = item.Id }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("CROSS JOIN", sql);
        Assert.Contains(" IN (", sql);
        Assert.DoesNotContain("INNER JOIN", sql);
    }

    /// <summary>A required key lookup can correlate an item collection without duplicating items.</summary>
    [Fact]
    public void JoinsUniqueOrderKeysInsideTheOptionalCollection()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => new
        {
            customer.Id,
            Items = context.OrderItems.Where(item =>
                customer.Orders.Select(order => order.Id).Contains(item.OrderId)).Select(item => item.Id).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.DoesNotContain(" IN (", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Matches(@"INNER JOIN .+ ON ""\w+""\.""OrderId"" = ""\w+""\.""Id""", sql);
        Assert.Contains("\"CustomerId\"", sql);
    }

    /// <summary>A projection which can repeat keys must retain the membership check.</summary>
    [Fact]
    public void DoesNotJoinOnANonUniqueMembershipKey()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => new
        {
            customer.Id,
            Items = context.OrderItems.Where(item =>
                customer.Orders.Select(order => order.CustomerId).Contains(item.OrderId)).Select(item => item.Id).ToList()
        }).ToQueryString();

        Assert.Contains(" IN (", sql);
        Assert.DoesNotContain("INNER JOIN", sql);
    }

    /// <summary>An inner join key captured from the parent belongs on the outer collection join.</summary>
    [Fact]
    public void PreservesEmptyCollectionsWithAParentJoinKey()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(parent => new
        {
            parent.Id,
            Matches = context.OrderItems.Join(context.Orders, item => parent.Id, order => order.CustomerId,
                (item, order) => new { Item = item.Id, Order = order.Id }).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("CROSS JOIN", sql);
        Assert.Matches("ON \"\\w+\"[.]\"Id\" = \"\\w+\"[.]\"oe_join_\\d+\"", sql);
    }

    /// <summary>A missing grandchild must not acquire the name of a present customer.</summary>
    [Fact]
    public void CarriesThePresenceMarkerAcrossNestedCollections()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => new
        {
            customer.Id,
            Orders = customer.Orders.Where(order => order.Id > 1).Select(order => new
            {
                order.Id,
                Items = order.OrderItems.Where(item => item.Id > 2)
                    .Select(item => new { item.Id, Ancestor = customer.Name }).ToList()
            }).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("1 AS \"Ancestor\"", sql);
        Assert.Matches("\"Ancestor\" IS NOT NULL THEN \"\\w+\"[.]\"Name\"", sql);
        Assert.Contains("\"Id\" > 2", sql);
    }

    /// <summary>Repeated parent filters do not constrain the innermost table, even after DISTINCT.</summary>
    [Fact]
    public void ReusesTheRequiredParentEqualityForNestedRows()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => new
        {
            customer.Id,
            Orders = context.Orders.Where(order => order.CustomerId == customer.Id && order.Id > 1).Distinct()
                .Select(order => new
                {
                    order.Id,
                    Matches = context.OrderItems.Where(item => order.CustomerId == customer.Id)
                        .Select(item => new { item.Id, Parent = order.Id }).ToList()
                }).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("1 AS \"Parent\"", sql);
        Assert.Matches("\"Parent\" IS NOT NULL THEN \"\\w+\"[.]\"Id\"", sql);
        Assert.Contains("\"Id\" > 1", sql);
    }

    /// <summary>Duplicate elimination belongs to one customer, including customers without orders.</summary>
    [Fact]
    public void PartitionsBothSidesOfACollectionUnion()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => new
        {
            customer.Id,
            Statuses = context.Orders.Where(order => order.CustomerId == customer.Id && order.Id > 1)
                .Select(order => order.Status)
                .Union(context.Orders.Where(order => order.CustomerId == customer.Id && order.Id < 10)
                    .Select(order => order.Status)).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("UNION", sql);
        Assert.DoesNotContain("UNION ALL", sql);
        Assert.Contains("\"Id\" > 1", sql);
        Assert.Contains("\"Id\" < 10", sql);
        Assert.Equal(2, sql.Split("\"CustomerId\" AS \"oe_correlation\"").Length - 1);
        Assert.Matches("ON \"\\w+\"[.]\"oe_correlation\" = \"\\w+\"[.]\"Id\"", sql);
    }

    /// <summary>A range can match several keys and projecting them would change UNION semantics.</summary>
    [Fact]
    public void DoesNotPartitionAUnionOnARange()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Select(customer => new
        {
            customer.Id,
            Statuses = context.Orders.Where(order => order.CustomerId == customer.Id).Select(order => order.Status)
                .Union(context.Orders.Where(order => order.CustomerId < customer.Id)
                    .Select(order => order.Status)).ToList()
        }).ToQueryString();

        Assert.Contains("UNION", sql);
        Assert.DoesNotContain("oe_correlation", sql);
    }

    /// <summary>A second collection bound to the same owner can join through the first collection's key.</summary>
    [Fact]
    public void JoinsSiblingCollectionsThroughTheirSharedForeignKey()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.OrderBy(customer => customer.Id).Take(3).Select(customer => new
        {
            customer.Id,
            Orders = customer.Orders.Select(order => new
            {
                order.Id,
                customer.Name,
                OtherOrders = customer.Orders.Select(other => new { other.Id, other.CustomerId }).ToList()
            }).ToList()
        }).ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Matches("\"CustomerId\" = \"\\w+\"[.]\"CustomerId\"", sql);
        Assert.Contains("IS NOT NULL THEN", sql);
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline")
            .Options;
        return new ECommerceTestContext(options);
    }
}
