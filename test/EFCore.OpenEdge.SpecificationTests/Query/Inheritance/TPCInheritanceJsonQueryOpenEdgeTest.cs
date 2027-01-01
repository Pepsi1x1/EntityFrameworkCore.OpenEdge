using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPCInheritanceJsonQuery specifications on OpenEdge.</summary>
public sealed class TPCInheritanceJsonQueryOpenEdgeTest(OpenEdgeTPCInheritanceJsonQueryFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCInheritanceJsonQueryRelationalTestBase<OpenEdgeTPCInheritanceJsonQueryFixture>(fixture, output);
