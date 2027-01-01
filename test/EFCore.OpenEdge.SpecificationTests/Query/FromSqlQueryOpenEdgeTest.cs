// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../EFCore-LICENSE.txt.
// Raw SQL cases adapted from dotnet/efcore v11.0.1, test/EFCore.Relational.Specification.Tests/Query/FromSqlQueryTestBase.cs.

using System;
using System.Data.Common;
using System.Data.Odbc;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core FromSqlQuery specifications on OpenEdge.</summary>
public sealed class FromSqlQueryOpenEdgeTest(OpenEdgeNorthwindRawSqlQueryFixture fixture)
    : FromSqlQueryTestBase<OpenEdgeNorthwindRawSqlQueryFixture>(fixture)
{
    // OpenEdge requires a row source for constants and a type for NULL in a SELECT list.
    private const string CONSTANT_CUSTOMER_SQL =
        "SELECT 'ALFKI' AS [CustomerID] FROM SYSPROGRESS.SYSCALCTABLE";
    private const string PARAMETER_CUSTOMER_SQL =
        "SELECT [CustomerID] FROM [Customers] WHERE [CustomerID] = {0}";
    private const string NULL_CUSTOMER_SQL =
        "SELECT CAST(NULL AS VARCHAR(5)) AS [CustomerID] FROM [Customers] WHERE [City] = 'Berlin'";
    private const string NULL_DISCONTINUED_SQL = """
        SELECT [ProductID], [ProductName], [SupplierID], [UnitPrice], [UnitsInStock], CAST(NULL AS BIT) AS [Discontinued]
        FROM [Products]
        """;

    /// <inheritdoc />
    protected override DbParameter CreateDbParameter(string name, object value)
        => new OdbcParameter(name, value);

    /// <inheritdoc />
    public override Task Keyless_entity_with_all_nulls(bool async)
        => base.AssertQuery(
            async,
            source => ((DbSet<OrderQuery>)source.Set<OrderQuery>())
                .FromSqlRaw(base.NormalizeDelimitersInRawString(NULL_CUSTOMER_SQL))
                .IgnoreQueryFilters(),
            source => source.Set<Customer>().Where(c => c.City == "Berlin").Select(c => new OrderQuery(null!)));

    /// <inheritdoc />
    public override async Task FromSql_used_twice_without_parameters(bool async)
    {
        await base.AssertAny(async, this.ConstantCustomer, ExpectedCustomer);
        await base.AssertAny(async, this.ConstantCustomer, ExpectedCustomer);
    }

    /// <inheritdoc />
    public override async Task FromSql_used_twice_with_parameters(bool async)
    {
        await base.AssertAny(async, this.ParameterizedCustomer, ExpectedCustomer);
        await base.AssertAny(async, this.ParameterizedCustomer, ExpectedCustomer);
    }

    /// <inheritdoc />
    public override async Task FromSql_Count_used_twice_without_parameters(bool async)
    {
        await base.AssertCount(async, this.ConstantCustomer, ExpectedCustomer);
        await base.AssertCount(async, this.ConstantCustomer, ExpectedCustomer);
    }

    /// <inheritdoc />
    public override async Task FromSql_Count_used_twice_with_parameters(bool async)
    {
        await base.AssertCount(async, this.ParameterizedCustomer, ExpectedCustomer);
        await base.AssertCount(async, this.ParameterizedCustomer, ExpectedCustomer);
    }

    /// <inheritdoc />
    public override async Task Bad_data_error_handling_null(bool async)
    {
        using DbContext context = base.CreateContext();
        IQueryable<Product> products = this.ProductsWithNullDiscontinued(context);
        string expected = RelationalStrings.ErrorMaterializingPropertyNullReference("Product", "Discontinued", typeof(bool));
        await AssertMaterializationErrorAsync(async, products, expected);
    }

    /// <inheritdoc />
    public override async Task Bad_data_error_handling_null_no_tracking(bool async)
    {
        using DbContext context = base.CreateContext();
        IQueryable<Product> products = this.ProductsWithNullDiscontinued(context).AsNoTracking();
        string expected = RelationalStrings.ErrorMaterializingPropertyNullReference("Product", "Discontinued", typeof(bool));
        await AssertMaterializationErrorAsync(async, products, expected);
    }

    /// <inheritdoc />
    public override async Task Bad_data_error_handling_null_projection(bool async)
    {
        using DbContext context = base.CreateContext();
        IQueryable<bool> values = this.ProductsWithNullDiscontinued(context).Select(p => p.Discontinued);
        string expected = RelationalStrings.ErrorMaterializingValueNullReference(typeof(bool));
        await AssertMaterializationErrorAsync(async, values, expected);
    }

    private IQueryable<OrderQuery> ConstantCustomer(ISetSource source)
        => ((DbSet<OrderQuery>)source.Set<OrderQuery>())
            .FromSqlRaw(base.NormalizeDelimitersInRawString(CONSTANT_CUSTOMER_SQL))
            .IgnoreQueryFilters();

    private IQueryable<OrderQuery> ParameterizedCustomer(ISetSource source)
        => ((DbSet<OrderQuery>)source.Set<OrderQuery>())
            .FromSqlRaw(base.NormalizeDelimitersInRawString(PARAMETER_CUSTOMER_SQL), "ALFKI")
            .IgnoreQueryFilters();

    private static IQueryable<OrderQuery> ExpectedCustomer(ISetSource source)
        => source.Set<Customer>().Where(c => c.CustomerID == "ALFKI").Select(c => new OrderQuery(c.CustomerID));

    private IQueryable<Product> ProductsWithNullDiscontinued(DbContext context)
        => context.Set<Product>().FromSqlRaw(base.NormalizeDelimitersInRawString(NULL_DISCONTINUED_SQL));

    private static async Task AssertMaterializationErrorAsync<T>(bool async, IQueryable<T> query, string expected)
    {
        InvalidOperationException error = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())
            : Assert.Throws<InvalidOperationException>(() => query.ToList());
        Assert.Equal(expected, error.Message);
    }
}
