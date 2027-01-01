using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPHInheritanceJsonQuery specifications on OpenEdge.</summary>
public sealed class TPHInheritanceJsonQueryOpenEdgeTest(OpenEdgeTPHInheritanceJsonQueryFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPHInheritanceJsonQueryRelationalTestBase<OpenEdgeTPHInheritanceJsonQueryFixture>(fixture, output);
