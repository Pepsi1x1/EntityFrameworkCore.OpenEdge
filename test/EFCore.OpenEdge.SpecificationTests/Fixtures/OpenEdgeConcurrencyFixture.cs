using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestModels.ConcurrencyModel;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Uses EF's relational concurrency model with binary version values.</summary>
public sealed class OpenEdgeConcurrencyFixture : F1RelationalFixture<byte[]>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public override TestHelpers TestHelpers => OpenEdgeTestHelpers.Instance;

    /// <inheritdoc />
    protected override void BuildModelExternal(ModelBuilder modelBuilder)
    {
        base.BuildModelExternal(modelBuilder);
        modelBuilder.Entity<Chassis>().Property<byte[]>("Version").UseOpenEdgeSaveChangesVersion();
        modelBuilder.Entity<Driver>().Property<byte[]>("Version").UseOpenEdgeSaveChangesVersion();
        modelBuilder.Entity<Team>().Property<byte[]>("Version").UseOpenEdgeSaveChangesVersion();
        modelBuilder.Entity<Sponsor>().Property<byte[]>("Version").UseOpenEdgeSaveChangesVersion();
        modelBuilder.Entity<TitleSponsor>().OwnsOne(sponsor => sponsor.Details,
            owned => owned.Property<byte[]>("Version").UseOpenEdgeSaveChangesVersion());
    }
}
