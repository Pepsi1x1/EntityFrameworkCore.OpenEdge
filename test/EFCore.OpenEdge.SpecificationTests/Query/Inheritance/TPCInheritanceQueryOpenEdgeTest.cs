using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPCInheritanceQuery specifications on OpenEdge.</summary>
public sealed class TPCInheritanceQueryOpenEdgeTest(OpenEdgeTPCInheritanceQueryFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCInheritanceQueryTestBase<OpenEdgeTPCInheritanceQueryFixture>(fixture, output);
