using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPTInheritanceQuery specifications on OpenEdge.</summary>
public sealed class TPTInheritanceQueryOpenEdgeTest(OpenEdgeTPTInheritanceQueryFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTInheritanceQueryTestBase<OpenEdgeTPTInheritanceQueryFixture>(fixture, output);
