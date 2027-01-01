using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core IncludeOneToOne specifications on OpenEdge.</summary>
public sealed class IncludeOneToOneOpenEdgeTest(OpenEdgeIncludeOneToOneFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.IncludeOneToOneTestBase<OpenEdgeIncludeOneToOneFixture>(fixture);
