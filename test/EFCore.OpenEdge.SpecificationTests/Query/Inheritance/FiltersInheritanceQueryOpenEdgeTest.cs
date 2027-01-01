using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core FiltersInheritanceQuery specifications on OpenEdge.</summary>
public sealed class FiltersInheritanceQueryOpenEdgeTest(OpenEdgeTPHFiltersInheritanceQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.FiltersInheritanceQueryTestBase<OpenEdgeTPHFiltersInheritanceQueryFixture>(fixture);
