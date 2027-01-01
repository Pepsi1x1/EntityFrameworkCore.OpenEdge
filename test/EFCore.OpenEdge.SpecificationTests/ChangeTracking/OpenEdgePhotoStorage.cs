using System;
using System.Data.Common;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Installs the byte reader for relationship tests that order photos by their first byte.</summary>
internal static class OpenEdgePhotoStorage
{
    internal static DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder)
        => builder.UseAsyncSeeding(async (context, _, cancellationToken) =>
        {
            string? owner = context.Model.GetDefaultSchema();
            if (owner == null || !owner.StartsWith("EFSPEC_", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Photo access requires an isolated test owner.");
            }

            await context.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                await using DbCommand command = context.Database.GetDbConnection().CreateCommand();
                command.Transaction = context.Database.CurrentTransaction?.GetDbTransaction();
                command.CommandText = OpenEdgeBinaryFunctions.CreateSql(owner);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        });
}
