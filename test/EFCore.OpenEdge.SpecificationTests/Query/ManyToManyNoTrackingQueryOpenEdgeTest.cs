using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core ManyToManyNoTrackingQuery specifications on OpenEdge.</summary>
public sealed class ManyToManyNoTrackingQueryOpenEdgeTest(OpenEdgeManyToManyQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.ManyToManyNoTrackingQueryRelationalTestBase<OpenEdgeManyToManyQueryFixture>(fixture);
