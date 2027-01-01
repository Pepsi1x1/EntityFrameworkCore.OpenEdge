using System.Threading;
using System.Threading.Tasks;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities;

/// <summary>Enables server-side JSON lookups for models with bounded test documents.</summary>
internal static class OpenEdgeJsonStorage
{
    internal static DbContextOptionsBuilder AddLookup(DbContextOptionsBuilder builder)
        => builder.UseAsyncSeeding((context, _, cancellationToken) => InstallAsync(context, cancellationToken));

    internal static DbContextOptionsBuilder AddUpdates(DbContextOptionsBuilder builder)
        => builder.UseAsyncSeeding(async (context, _, cancellationToken) =>
        {
            await InstallAsync(context, cancellationToken);
            await OpenEdgeTestFunction.InstallAsync(context, OpenEdgeJsonUpdateFunctions.CreateSql, cancellationToken);
        });

    internal static Task InstallAsync(DbContext context, CancellationToken cancellationToken = default)
        => OpenEdgeTestFunction.InstallAsync(context, OpenEdgeJsonFunctions.CreateSql, cancellationToken);

    internal static void ConfigurePrimitiveCollections(ModelBuilder modelBuilder)
    {
        foreach (IMutableEntityType type in modelBuilder.Model.GetEntityTypes())
        {
            foreach (IMutableProperty property in type.GetDeclaredProperties())
            {
                if (property.GetElementType() != null)
                {
                    property.SetMaxLength(OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH);
                }
            }
        }
    }

    internal static void Configure(ModelBuilder builder)
    {
        foreach (IMutableEntityType entity in builder.Model.GetEntityTypes())
        {
            if (entity.FindOwnership()?.PrincipalEntityType.IsMappedToJson() != true)
            {
                ConfigureContainer(entity);
            }
        }
    }

    private static void ConfigureContainer(IMutableTypeBase type)
    {
        if (type.IsMappedToJson())
        {
            // Nested types share their outermost document's column.
            type.SetContainerColumnType($"varchar({OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH})");
            return;
        }

        foreach (IMutableComplexProperty property in type.GetDeclaredComplexProperties())
        {
            ConfigureContainer(property.ComplexType);
        }
    }
}
