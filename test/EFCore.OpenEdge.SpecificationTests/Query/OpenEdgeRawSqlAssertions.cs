using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Checks the same error contract for entities and unmapped types.</summary>
internal static class OpenEdgeRawSqlAssertions
{
    // OpenEdge requires an explicit type for NULL in a projection.
    internal const string NULL_DISCONTINUED_SQL = """
        SELECT [ProductID], [ProductName], [SupplierID], [UnitPrice], [UnitsInStock], CAST(NULL AS BIT) AS [Discontinued]
        FROM [Products]
        """;

    internal static async Task AssertMaterializationErrorAsync<T>(bool async, IQueryable<T> query, string expected)
    {
        InvalidOperationException error = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())
            : Assert.Throws<InvalidOperationException>(() => query.ToList());
        Assert.Equal(expected, error.Message);
    }
}
