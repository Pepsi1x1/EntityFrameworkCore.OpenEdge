using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPCFiltersInheritanceQuery specifications on OpenEdge.</summary>
public sealed class TPCFiltersInheritanceQueryOpenEdgeTest(OpenEdgeTPCFiltersInheritanceQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCFiltersInheritanceQueryTestBase<OpenEdgeTPCFiltersInheritanceQueryFixture>(fixture);
