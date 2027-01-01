using System;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks structural comparisons of constructed keys in predicates.</summary>
public sealed class OpenEdgeRowComparisonTests
{
    /// <summary>Anonymous type components keep their mapped parameter types.</summary>
    [Fact]
    public void AnonymousKeysCompareEveryComponent()
    {
        using ECommerceTestContext context = CreateContext();
        string city = "Boston";
        int age = 23;
        string sql = context.Customers.Where(customer => new { customer.City, customer.Age }
            == new { City = city, Age = age }).ToQueryString();

        Assert.Contains("\"City\" = ?", sql);
        Assert.Contains(" AND ", sql);
        Assert.Contains("\"Age\" = ?", sql);
    }

    /// <summary>Tuple inequality succeeds when one member differs, including a missing string.</summary>
    [Fact]
    public void TupleInequalityPreservesNullableMembers()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Where(customer => new Tuple<string, int>(customer.Email, customer.Age)
            != new Tuple<string, int>("a@example.org", 23)).ToQueryString();

        Assert.Contains("\"Email\" <> 'a@example.org'", sql);
        Assert.Contains("\"Email\" IS NULL", sql);
        Assert.Contains(" OR ", sql);
        Assert.Contains("\"Age\" <> 23", sql);
    }

    /// <summary>A folded tuple on the left must also use the corresponding store types.</summary>
    [Fact]
    public void TupleFactoryOnEitherSideSupportsANullLiteral()
    {
        using ECommerceTestContext context = CreateContext();
        string sql = context.Customers.Where(customer => Tuple.Create((string)null, 2)
            == Tuple.Create(customer.City, customer.Id)).ToQueryString();

        Assert.Contains("\"City\" IS NULL", sql);
        Assert.Contains(" AND ", sql);
        Assert.Contains("\"Id\"", sql);
    }

    /// <summary>Two new objects produced by independent range variables have no shared identity.</summary>
    [Fact]
    public void RejectsReferenceComparisonsBetweenIndependentAnonymousRows()
    {
        using ECommerceTestContext context = CreateContext();
        IQueryable<int> query = from first in context.Customers
                                from second in context.Customers
                                where new { first.City, first.Age } == new { second.City, second.Age }
                                select first.Id;

        Assert.Throws<InvalidOperationException>(() => query.ToQueryString());
    }

    /// <summary>Do not invent row semantics for reference comparisons on arbitrary classes.</summary>
    [Fact]
    public void UserDefinedReferenceTypesAreNotRowKeys()
    {
        using ECommerceTestContext context = CreateContext();
        IQueryable<int> query = context.Customers.Where(customer => new Box<int>(customer.Id) == new Box<int>(2))
            .Select(customer => customer.Id);

        Assert.Throws<InvalidOperationException>(() => query.ToQueryString());
    }

    private static ECommerceTestContext CreateContext()
    {
        DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new ECommerceTestContext(options);
    }

    private sealed class Box<T>
    {
        public Box(T value)
        {
            this.Value = value;
        }

        public T Value { get; }
    }
}
