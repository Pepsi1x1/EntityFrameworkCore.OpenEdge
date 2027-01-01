using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core FieldsOnlyLoad specifications on OpenEdge.</summary>
public sealed class FieldsOnlyLoadOpenEdgeTest(OpenEdgeFieldsOnlyLoadFixture fixture)
    : Microsoft.EntityFrameworkCore.FieldsOnlyLoadTestBase<OpenEdgeFieldsOnlyLoadFixture>(fixture);
