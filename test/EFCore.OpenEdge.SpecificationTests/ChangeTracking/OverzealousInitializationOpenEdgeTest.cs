using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core OverzealousInitialization specifications on OpenEdge.</summary>
public sealed class OverzealousInitializationOpenEdgeTest(OpenEdgeOverzealousInitializationFixture fixture)
    : Microsoft.EntityFrameworkCore.OverzealousInitializationTestBase<OpenEdgeOverzealousInitializationFixture>(fixture);
