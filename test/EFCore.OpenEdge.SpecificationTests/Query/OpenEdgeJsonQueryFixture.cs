using System;
using System.Data.Common;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestModels.JsonQuery;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Uses bounded JSON columns and a lookup function in the fixture's isolated schema.</summary>
public sealed class OpenEdgeJsonQueryFixture : JsonQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        OpenEdgeNestedCollections.Configure(modelBuilder);
        foreach (IMutableEntityType entity in modelBuilder.Model.GetEntityTypes())
        {
            if (entity.IsMappedToJson() && entity.FindOwnership()?.PrincipalEntityType.IsMappedToJson() != true)
            {
                entity.SetContainerColumnType($"varchar({OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH})");
            }
        }
    }

    protected override async Task SeedAsync(JsonQueryContext context)
    {
        string? owner = context.Model.GetDefaultSchema();
        if (owner == null || !owner.StartsWith("EFSPEC_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("JSON functions require an isolated test schema.");
        }

        await context.Database.OpenConnectionAsync();
        try
        {
            await using DbCommand command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = OpenEdgeJsonFunctions.CreateSql(owner);
            await command.ExecuteNonQueryAsync();
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }

        await base.SeedAsync(context);
    }
}
