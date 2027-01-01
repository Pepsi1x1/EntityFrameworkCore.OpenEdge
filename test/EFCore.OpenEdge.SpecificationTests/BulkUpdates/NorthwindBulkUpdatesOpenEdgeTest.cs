using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.BulkUpdates;

/// <summary>Runs the EF Core NorthwindBulkUpdates specifications on OpenEdge.</summary>
public sealed class NorthwindBulkUpdatesOpenEdgeTest(OpenEdgeNorthwindBulkUpdatesFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.BulkUpdates.NorthwindBulkUpdatesRelationalTestBase<OpenEdgeNorthwindBulkUpdatesFixture>(fixture, output);
