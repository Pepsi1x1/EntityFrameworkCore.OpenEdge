using EFCore.OpenEdge.SpecificationTests.Fixtures;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core DataAnnotation specifications on OpenEdge.</summary>
public sealed class DataAnnotationOpenEdgeTest(OpenEdgeDataAnnotationFixture fixture)
    : Microsoft.EntityFrameworkCore.DataAnnotationRelationalTestBase<OpenEdgeDataAnnotationFixture>(fixture)
{
    protected override TestHelpers TestHelpers => OpenEdgeTestHelpers.Instance;

    internal static void ConfigureTimestamp(ModelBuilder modelBuilder)
    {
        // Verify EF applied [Timestamp] before choosing OpenEdge's generator.
        PropertyBuilder<byte[]> timestamp = modelBuilder.Entity<Two>().Property(entity => entity.Timestamp!);
        Assert.True(timestamp.Metadata.IsConcurrencyToken);
        Assert.Equal(ValueGenerated.OnAddOrUpdate, timestamp.Metadata.ValueGenerated);
        timestamp.UseOpenEdgeSaveChangesVersion();
    }

    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => OpenEdgeTestHelpers.EnlistContext(facade, transaction);
}
