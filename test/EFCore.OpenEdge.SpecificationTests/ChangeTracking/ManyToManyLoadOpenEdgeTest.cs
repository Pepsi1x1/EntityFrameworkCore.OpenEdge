using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core ManyToManyLoad specifications on OpenEdge.</summary>
public sealed class ManyToManyLoadOpenEdgeTest(OpenEdgeManyToManyLoadFixture fixture)
    : Microsoft.EntityFrameworkCore.ManyToManyLoadTestBase<OpenEdgeManyToManyLoadFixture>(fixture);
