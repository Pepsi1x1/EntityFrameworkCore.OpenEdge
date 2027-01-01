using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core TableSplitting specifications on OpenEdge.</summary>
public sealed class TableSplittingOpenEdgeTest(Microsoft.EntityFrameworkCore.NonSharedFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.TableSplittingTestBase(fixture, output)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
