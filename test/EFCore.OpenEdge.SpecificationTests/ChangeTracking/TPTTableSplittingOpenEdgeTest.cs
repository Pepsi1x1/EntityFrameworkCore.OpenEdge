using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core TPTTableSplitting specifications on OpenEdge.</summary>
public sealed class TPTTableSplittingOpenEdgeTest(Microsoft.EntityFrameworkCore.NonSharedFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.TPTTableSplittingTestBase(fixture, output)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
