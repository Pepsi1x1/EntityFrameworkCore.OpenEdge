using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Creates EF's NullSemanticsQuery model in a dedicated OpenEdge schema.</summary>
public sealed class OpenEdgeNullSemanticsQueryFixture : Microsoft.EntityFrameworkCore.Query.NullSemanticsQueryFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
