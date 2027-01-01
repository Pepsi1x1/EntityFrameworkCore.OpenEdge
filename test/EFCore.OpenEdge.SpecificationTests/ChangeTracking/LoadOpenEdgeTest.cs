using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core Load specifications on OpenEdge.</summary>
public sealed class LoadOpenEdgeTest(OpenEdgeLoadFixture fixture)
    : Microsoft.EntityFrameworkCore.LoadTestBase<OpenEdgeLoadFixture>(fixture);
