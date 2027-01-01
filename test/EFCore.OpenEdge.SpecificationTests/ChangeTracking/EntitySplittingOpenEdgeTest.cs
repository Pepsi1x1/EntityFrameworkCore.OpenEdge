using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core EntitySplitting specifications on OpenEdge.</summary>
public sealed class EntitySplittingOpenEdgeTest(Microsoft.EntityFrameworkCore.NonSharedFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.EntitySplittingTestBase(fixture, output)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
