using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPTInheritanceTableSplittingQuery specifications on OpenEdge.</summary>
public sealed class TPTInheritanceTableSplittingQueryOpenEdgeTest(OpenEdgeTPTInheritanceQueryFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTInheritanceTableSplittingQueryRelationalTestBase<OpenEdgeTPTInheritanceQueryFixture>(fixture, output);
