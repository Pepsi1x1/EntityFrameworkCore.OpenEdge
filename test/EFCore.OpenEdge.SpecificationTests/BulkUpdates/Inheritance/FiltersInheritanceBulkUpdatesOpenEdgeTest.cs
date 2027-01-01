using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.BulkUpdates.Inheritance;

/// <summary>Runs the EF Core FiltersInheritanceBulkUpdates specifications on OpenEdge.</summary>
public sealed class FiltersInheritanceBulkUpdatesOpenEdgeTest(OpenEdgeTPHFiltersInheritanceBulkUpdatesFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.BulkUpdates.Inheritance.FiltersInheritanceBulkUpdatesRelationalTestBase<OpenEdgeTPHFiltersInheritanceBulkUpdatesFixture>(fixture, output)
{
    protected override void ClearLog() => ((TestSqlLoggerFactory)base.Fixture.ListLoggerFactory).Clear();
}
