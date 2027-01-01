using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core UdfDbFunction specifications on OpenEdge.</summary>
public sealed class UdfDbFunctionOpenEdgeTest(OpenEdgeUdfDbFunctionFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.UdfDbFunctionTestBase<OpenEdgeUdfDbFunctionFixture>(fixture);
