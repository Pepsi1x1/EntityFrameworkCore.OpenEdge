using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities;

/// <summary>Creates a SQL function in the current test schema and seeding transaction.</summary>
internal static class OpenEdgeTestFunction
{
    internal static async Task InstallAsync(
        DbContext context,
        Func<string, string> createSql,
        CancellationToken cancellationToken = default)
    {
        string? owner = context.Model.GetDefaultSchema();
        if (owner == null || !owner.StartsWith("EFSPEC_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Test functions require an isolated test schema.");
        }

        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using DbCommand command = context.Database.GetDbConnection().CreateCommand();
            command.Transaction = context.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = createSql(owner);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }
}
