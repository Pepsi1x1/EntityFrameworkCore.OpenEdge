using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPTFiltersInheritanceQuery specifications on OpenEdge.</summary>
public sealed class TPTFiltersInheritanceQueryOpenEdgeTest(OpenEdgeTPTInheritanceQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTFiltersInheritanceQueryTestBase<OpenEdgeTPTInheritanceQueryFixture>(fixture);
