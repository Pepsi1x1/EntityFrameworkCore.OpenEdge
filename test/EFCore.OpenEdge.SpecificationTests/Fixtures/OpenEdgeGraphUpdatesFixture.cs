using EFCore.OpenEdge.SpecificationTests.ChangeTracking;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the GraphUpdates model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeGraphUpdatesFixture : GraphUpdatesTestBase<OpenEdgeGraphUpdatesFixture>.GraphUpdatesFixtureBase
{
    /// <inheritdoc />
    public override bool NoStoreCascades => true;

    protected override string StoreName => nameof(OpenEdgeGraphUpdatesFixture);

    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);

        GraphUpdatesOpenEdgeTest.ConfigureStoreGeneration(modelBuilder);
        OpenEdgeGraphDeleteActions.Configure(modelBuilder, clientCascade: this.NoStoreCascades);
    }
}
