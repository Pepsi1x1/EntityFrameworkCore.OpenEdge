using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Creates EF's Find model in a dedicated OpenEdge schema.</summary>
public sealed class OpenEdgeFindFixture : Microsoft.EntityFrameworkCore.FindTestBase<OpenEdgeFindFixture>.FindFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
