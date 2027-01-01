using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPCInheritanceTableSplittingQuery specifications on OpenEdge.</summary>
public sealed class TPCInheritanceTableSplittingQueryOpenEdgeTest(OpenEdgeTPCInheritanceQueryFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCInheritanceTableSplittingQueryRelationalTestBase<OpenEdgeTPCInheritanceQueryFixture>(fixture, output);
