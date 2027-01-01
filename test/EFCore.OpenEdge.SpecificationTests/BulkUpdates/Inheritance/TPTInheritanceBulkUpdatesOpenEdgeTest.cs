using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.BulkUpdates.Inheritance;

/// <summary>Runs the EF Core TPTInheritanceBulkUpdates specifications on OpenEdge.</summary>
public sealed class TPTInheritanceBulkUpdatesOpenEdgeTest(OpenEdgeTPTInheritanceBulkUpdatesFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.BulkUpdates.Inheritance.TPTInheritanceBulkUpdatesTestBase<OpenEdgeTPTInheritanceBulkUpdatesFixture>(fixture, output);
