using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.BulkUpdates.Inheritance;

/// <summary>Runs the EF Core TPCInheritanceBulkUpdates specifications on OpenEdge.</summary>
public sealed class TPCInheritanceBulkUpdatesOpenEdgeTest(OpenEdgeTPCInheritanceBulkUpdatesFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.BulkUpdates.Inheritance.TPCInheritanceBulkUpdatesTestBase<OpenEdgeTPCInheritanceBulkUpdatesFixture>(fixture, output);
