using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core PropertyValues specifications on OpenEdge.</summary>
public sealed class PropertyValuesOpenEdgeTest(OpenEdgePropertyValuesFixture fixture)
    : Microsoft.EntityFrameworkCore.PropertyValuesRelationalTestBase<OpenEdgePropertyValuesFixture>(fixture);
