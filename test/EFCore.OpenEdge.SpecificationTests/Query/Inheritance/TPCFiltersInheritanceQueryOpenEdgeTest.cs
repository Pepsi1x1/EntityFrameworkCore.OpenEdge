using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPCFiltersInheritanceQuery specifications on OpenEdge.</summary>
public sealed class TPCFiltersInheritanceQueryOpenEdgeTest(OpenEdgeTPCInheritanceQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCFiltersInheritanceQueryTestBase<OpenEdgeTPCInheritanceQueryFixture>(fixture);
