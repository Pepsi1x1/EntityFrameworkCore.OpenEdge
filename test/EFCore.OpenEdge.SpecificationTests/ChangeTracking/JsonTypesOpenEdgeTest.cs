using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core JsonTypes specifications on OpenEdge.</summary>
public sealed class JsonTypesOpenEdgeTest(Microsoft.EntityFrameworkCore.NonSharedFixture fixture)
    : Microsoft.EntityFrameworkCore.JsonTypesRelationalTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
