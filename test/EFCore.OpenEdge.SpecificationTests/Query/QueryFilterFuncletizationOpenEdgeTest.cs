using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core QueryFilterFuncletization specifications on OpenEdge.</summary>
public sealed class QueryFilterFuncletizationOpenEdgeTest(OpenEdgeQueryFilterFuncletizationFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.QueryFilterFuncletizationTestBase<OpenEdgeQueryFilterFuncletizationFixture>(fixture);
