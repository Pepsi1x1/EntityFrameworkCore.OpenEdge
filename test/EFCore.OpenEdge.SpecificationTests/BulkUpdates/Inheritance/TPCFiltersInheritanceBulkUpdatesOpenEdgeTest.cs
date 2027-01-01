using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.BulkUpdates.Inheritance;

/// <summary>Runs the EF Core TPCFiltersInheritanceBulkUpdates specifications on OpenEdge.</summary>
public sealed class TPCFiltersInheritanceBulkUpdatesOpenEdgeTest(OpenEdgeTPCFiltersInheritanceBulkUpdatesFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.BulkUpdates.Inheritance.TPCFiltersInheritanceBulkUpdatesTestBase<OpenEdgeTPCFiltersInheritanceBulkUpdatesFixture>(fixture, output)
{
    protected override void ClearLog() => ((TestSqlLoggerFactory)base.Fixture.ListLoggerFactory).Clear();
}
