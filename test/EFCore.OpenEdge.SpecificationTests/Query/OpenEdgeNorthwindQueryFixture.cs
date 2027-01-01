using System;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Seeds the standard Northwind model using OpenEdge tables.</summary>
public sealed class OpenEdgeNorthwindQueryFixture : NorthwindQueryRelationalFixture<NoopModelCustomizer>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <summary>Checks the relational ordering requirement before any include queries reach OpenEdge.</summary>
    internal async Task AssertUnorderedLastAsync(Func<Task> query)
    {
        base.TestSqlLoggerFactory.Clear();
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(query);
        Assert.Equal(RelationalStrings.LastUsedWithoutOrderBy(nameof(Enumerable.Last)), error.Message);
        Assert.Empty(base.TestSqlLoggerFactory.SqlStatements);
    }
}
