using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core SpatialQuery specifications on OpenEdge.</summary>
public sealed class SpatialQueryOpenEdgeTest(OpenEdgeSpatialQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.SpatialQueryRelationalTestBase<OpenEdgeSpatialQueryFixture>(fixture);
