using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPHInheritanceQuery specifications on OpenEdge.</summary>
public sealed class TPHInheritanceQueryOpenEdgeTest(OpenEdgeTPHInheritanceQueryFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPHInheritanceQueryTestBase<OpenEdgeTPHInheritanceQueryFixture>(fixture, output);
