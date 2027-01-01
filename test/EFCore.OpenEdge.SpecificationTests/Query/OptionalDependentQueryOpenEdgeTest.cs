using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core OptionalDependentQuery specifications on OpenEdge.</summary>
public sealed class OptionalDependentQueryOpenEdgeTest(OpenEdgeOptionalDependentQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.OptionalDependentQueryTestBase<OpenEdgeOptionalDependentQueryFixture>(fixture);
