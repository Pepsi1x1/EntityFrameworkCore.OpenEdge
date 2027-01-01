using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core ConcurrencyDetectorEnabled specifications on OpenEdge.</summary>
public sealed class ConcurrencyDetectorEnabledOpenEdgeTest(OpenEdgeConcurrencyDetectorFixture fixture)
    : Microsoft.EntityFrameworkCore.ConcurrencyDetectorEnabledRelationalTestBase<OpenEdgeConcurrencyDetectorFixture>(fixture);
