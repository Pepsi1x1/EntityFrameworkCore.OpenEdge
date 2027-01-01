using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the ConferencePlanner model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeConferencePlannerFixture : Microsoft.EntityFrameworkCore.ConferencePlannerTestBase<OpenEdgeConferencePlannerFixture>.ConferencePlannerFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
