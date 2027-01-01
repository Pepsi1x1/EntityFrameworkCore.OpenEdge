using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.BulkUpdates.Inheritance;

/// <summary>Runs the EF Core TPHInheritanceBulkUpdates specifications on OpenEdge.</summary>
public sealed class TPHInheritanceBulkUpdatesOpenEdgeTest(OpenEdgeTPHInheritanceBulkUpdatesFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.BulkUpdates.Inheritance.TPHInheritanceBulkUpdatesTestBase<OpenEdgeTPHInheritanceBulkUpdatesFixture>(fixture, output);
