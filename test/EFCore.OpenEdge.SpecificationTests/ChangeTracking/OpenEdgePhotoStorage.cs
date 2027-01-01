using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Installs the byte reader for relationship tests that order photos by their first byte.</summary>
internal static class OpenEdgePhotoStorage
{
    internal static DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder)
        => builder.UseAsyncSeeding((context, _, cancellationToken) =>
            OpenEdgeTestFunction.InstallAsync(context, OpenEdgeBinaryFunctions.CreateSql, cancellationToken));
}
