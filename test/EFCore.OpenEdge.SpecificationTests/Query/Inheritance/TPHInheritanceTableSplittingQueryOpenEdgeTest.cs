using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPHInheritanceTableSplittingQuery specifications on OpenEdge.</summary>
public sealed class TPHInheritanceTableSplittingQueryOpenEdgeTest(OpenEdgeTPHInheritanceQueryFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPHInheritanceTableSplittingQueryRelationalTestBase<OpenEdgeTPHInheritanceQueryFixture>(fixture, output);
