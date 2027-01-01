// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../EFCore-LICENSE.txt.
// Adapted from dotnet/efcore v11.0.1, test/EFCore.Relational.Specification.Tests/Query/SqlQueryTestBase.cs.

using System;
using System.Data.Common;
using System.Data.Odbc;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core SqlQuery specifications on OpenEdge.</summary>
public sealed class SqlQueryOpenEdgeTest(OpenEdgeNorthwindRawSqlQueryFixture fixture)
    : SqlQueryTestBase<OpenEdgeNorthwindRawSqlQueryFixture>(fixture)
{
    /// <inheritdoc />
    protected override DbParameter CreateDbParameter(string name, object value)
        => new OdbcParameter(name, value);

    /// <inheritdoc />
    public override async Task Bad_data_error_handling_null(bool async)
    {
        using DbContext context = base.CreateContext();
        IQueryable<UnmappedProduct> products = this.ProductsWithNullDiscontinued(context);
        string expected = RelationalStrings.ErrorMaterializingPropertyNullReference(nameof(UnmappedProduct), nameof(UnmappedProduct.Discontinued), typeof(bool));
        await OpenEdgeRawSqlAssertions.AssertMaterializationErrorAsync(async, products, expected);
    }

    /// <inheritdoc />
    public override async Task Bad_data_error_handling_null_no_tracking(bool async)
    {
        using DbContext context = base.CreateContext();
        IQueryable<UnmappedProduct> products = this.ProductsWithNullDiscontinued(context).AsNoTracking();
        string expected = RelationalStrings.ErrorMaterializingPropertyNullReference(nameof(UnmappedProduct), nameof(UnmappedProduct.Discontinued), typeof(bool));
        await OpenEdgeRawSqlAssertions.AssertMaterializationErrorAsync(async, products, expected);
    }

    /// <inheritdoc />
    public override async Task Bad_data_error_handling_null_projection(bool async)
    {
        using DbContext context = base.CreateContext();
        IQueryable<bool> values = this.ProductsWithNullDiscontinued(context).Select(p => p.Discontinued);
        string expected = RelationalStrings.ErrorMaterializingValueNullReference(typeof(bool));
        await OpenEdgeRawSqlAssertions.AssertMaterializationErrorAsync(async, values, expected);
    }

    private IQueryable<UnmappedProduct> ProductsWithNullDiscontinued(DbContext context)
        => context.Database.SqlQueryRaw<UnmappedProduct>(
            base.NormalizeDelimitersInRawString(OpenEdgeRawSqlAssertions.NULL_DISCONTINUED_SQL));
}
