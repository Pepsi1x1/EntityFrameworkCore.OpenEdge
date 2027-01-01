using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPTInheritanceJsonQuery specifications on OpenEdge.</summary>
public sealed class TPTInheritanceJsonQueryOpenEdgeTest(OpenEdgeTPTInheritanceJsonQueryFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTInheritanceJsonQueryRelationalTestBase<OpenEdgeTPTInheritanceJsonQueryFixture>(fixture, output);
