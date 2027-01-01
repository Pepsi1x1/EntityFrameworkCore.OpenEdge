using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core ConcurrencyDetectorDisabled specifications on OpenEdge.</summary>
public sealed class ConcurrencyDetectorDisabledOpenEdgeTest(OpenEdgeConcurrencyDetectorFixture fixture)
    : Microsoft.EntityFrameworkCore.ConcurrencyDetectorDisabledRelationalTestBase<OpenEdgeConcurrencyDetectorFixture>(fixture);
