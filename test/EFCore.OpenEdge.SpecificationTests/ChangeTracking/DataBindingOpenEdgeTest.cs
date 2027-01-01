using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core DataBinding specifications on OpenEdge.</summary>
public sealed class DataBindingOpenEdgeTest(OpenEdgeF1Fixture fixture)
    : Microsoft.EntityFrameworkCore.DataBindingTestBase<OpenEdgeF1Fixture>(fixture);
