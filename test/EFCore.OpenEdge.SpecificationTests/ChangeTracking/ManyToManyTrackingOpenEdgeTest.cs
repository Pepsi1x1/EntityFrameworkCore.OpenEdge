using System.Collections.Generic;
using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core ManyToManyTracking specifications on OpenEdge.</summary>
public sealed class ManyToManyTrackingOpenEdgeTest(OpenEdgeManyToManyTrackingFixture fixture)
    : ManyToManyTrackingRelationalTestBase<OpenEdgeManyToManyTrackingFixture>(fixture)
{
    /// <inheritdoc />
    protected override Dictionary<string, DeleteBehavior> CustomDeleteBehaviors => base.Fixture.ExpectedDeleteBehaviors;
}
