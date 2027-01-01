using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core ManyToManyFieldsLoad specifications on OpenEdge.</summary>
public sealed class ManyToManyFieldsLoadOpenEdgeTest(OpenEdgeManyToManyFieldsLoadFixture fixture)
    : Microsoft.EntityFrameworkCore.ManyToManyFieldsLoadTestBase<OpenEdgeManyToManyFieldsLoadFixture>(fixture);
