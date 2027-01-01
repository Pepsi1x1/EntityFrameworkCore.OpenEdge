using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the SpatialQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeSpatialQueryFixture : Microsoft.EntityFrameworkCore.Query.SpatialQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
