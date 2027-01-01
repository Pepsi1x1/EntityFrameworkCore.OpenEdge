using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestModels.BasicTypesModel;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations;

/// <summary>Installs the SQL byte functions only in the dedicated binary translation store.</summary>
public sealed class OpenEdgeByteArrayQueryFixture : OpenEdgeBasicTypesQueryFixture
{
    /// <inheritdoc />
    protected override string StoreName => nameof(OpenEdgeByteArrayQueryFixture);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        modelBuilder.Entity<BasicTypesEntity>().Property(entity => entity.ByteArray)
            .UseOpenEdgeByteAccess(BYTE_ARRAY_LENGTH, enableContains: true);
        modelBuilder.Entity<NullableBasicTypesEntity>().Property(entity => entity.ByteArray)
            .UseOpenEdgeByteAccess(BYTE_ARRAY_LENGTH, enableContains: true);
    }

    /// <inheritdoc />
    protected override async Task SeedAsync(BasicTypesContext context)
    {
        await OpenEdgeTestFunction.InstallAsync(context, OpenEdgeBinaryFunctions.CreateSql);
        await OpenEdgeTestFunction.InstallAsync(context, OpenEdgeBinaryFunctions.CreateContainsSql);
        await base.SeedAsync(context);
    }
}
