using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.BulkUpdates.Inheritance;

/// <summary>Runs the EF Core TPTFiltersInheritanceBulkUpdates specifications on OpenEdge.</summary>
public sealed class TPTFiltersInheritanceBulkUpdatesOpenEdgeTest(OpenEdgeTPTFiltersInheritanceBulkUpdatesFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.BulkUpdates.Inheritance.TPTFiltersInheritanceBulkUpdatesTestBase<OpenEdgeTPTFiltersInheritanceBulkUpdatesFixture>(fixture, output)
{
    protected override void ClearLog() => ((TestSqlLoggerFactory)base.Fixture.ListLoggerFactory).Clear();
}
