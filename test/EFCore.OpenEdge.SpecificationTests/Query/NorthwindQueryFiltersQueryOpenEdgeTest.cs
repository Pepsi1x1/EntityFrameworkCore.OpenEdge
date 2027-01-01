using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindQueryFiltersQuery specifications on OpenEdge.</summary>
public sealed class NorthwindQueryFiltersQueryOpenEdgeTest(OpenEdgeFilteredNorthwindFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindQueryFiltersQueryTestBase<OpenEdgeFilteredNorthwindFixture>(fixture);
