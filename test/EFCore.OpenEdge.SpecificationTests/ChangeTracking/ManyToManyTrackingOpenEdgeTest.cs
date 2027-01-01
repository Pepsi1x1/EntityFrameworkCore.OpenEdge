using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core ManyToManyTracking specifications on OpenEdge.</summary>
public sealed class ManyToManyTrackingOpenEdgeTest(OpenEdgeManyToManyTrackingFixture fixture)
    : Microsoft.EntityFrameworkCore.ManyToManyTrackingRelationalTestBase<OpenEdgeManyToManyTrackingFixture>(fixture);
