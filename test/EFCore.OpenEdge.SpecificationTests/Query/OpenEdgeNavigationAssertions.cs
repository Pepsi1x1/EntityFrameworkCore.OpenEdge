using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.TestModels.ComplexNavigationsModel;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Verifies relational expression validation for both complex navigation models.</summary>
internal static class OpenEdgeNavigationAssertions
{
    internal static async Task RejectQueryableResultAsync(Func<Task> query, TestSqlLoggerFactory log)
    {
        // EF issue #23302. The compiled shaper produces lists, but the result
        // selector requires a queryable collection. Validation precedes SQL.
        ArgumentException error = await Assert.ThrowsAsync<ArgumentException>(query);
        Assert.Contains("System.Linq.IQueryable", error.Message);
        Assert.Contains("System.Collections.Generic.List", error.Message);
        Assert.Contains(nameof(Level3), error.Message);
        Assert.Empty(log.SqlStatements);
    }
}
