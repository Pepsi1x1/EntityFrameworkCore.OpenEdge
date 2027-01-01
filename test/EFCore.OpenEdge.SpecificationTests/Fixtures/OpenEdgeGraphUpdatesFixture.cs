using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the GraphUpdates model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeGraphUpdatesFixture : Microsoft.EntityFrameworkCore.GraphUpdatesTestBase<OpenEdgeGraphUpdatesFixture>.GraphUpdatesFixtureBase
{
    protected override string StoreName => nameof(OpenEdgeGraphUpdatesFixture);

    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
