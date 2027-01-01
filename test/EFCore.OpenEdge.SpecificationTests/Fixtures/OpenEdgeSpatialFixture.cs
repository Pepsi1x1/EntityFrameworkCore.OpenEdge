using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the Spatial model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeSpatialFixture : Microsoft.EntityFrameworkCore.SpatialFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
