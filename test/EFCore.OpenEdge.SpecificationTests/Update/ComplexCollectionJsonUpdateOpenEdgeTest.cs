using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Update;

/// <summary>Runs the EF Core ComplexCollectionJsonUpdate specifications on OpenEdge.</summary>
public sealed class ComplexCollectionJsonUpdateOpenEdgeTest(OpenEdgeComplexCollectionJsonUpdateFixture fixture)
    : Microsoft.EntityFrameworkCore.Update.ComplexCollectionJsonUpdateTestBase<OpenEdgeComplexCollectionJsonUpdateFixture>(fixture);
