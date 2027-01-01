using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.BulkUpdates.Inheritance;

/// <summary>Runs the EF Core TPCFiltersInheritanceBulkUpdates specifications on OpenEdge.</summary>
public sealed class TPCFiltersInheritanceBulkUpdatesOpenEdgeTest(OpenEdgeTPCInheritanceBulkUpdatesFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.BulkUpdates.Inheritance.TPCFiltersInheritanceBulkUpdatesTestBase<OpenEdgeTPCInheritanceBulkUpdatesFixture>(fixture, output)
{
    protected override void ClearLog() => ((TestSqlLoggerFactory)base.Fixture.ListLoggerFactory).Clear();
}
