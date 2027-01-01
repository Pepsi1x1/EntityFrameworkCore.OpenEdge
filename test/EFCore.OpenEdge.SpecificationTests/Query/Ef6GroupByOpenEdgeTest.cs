using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core Ef6GroupBy specifications on OpenEdge.</summary>
public sealed class Ef6GroupByOpenEdgeTest(OpenEdgeEf6GroupByFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Ef6GroupByTestBase<OpenEdgeEf6GroupByFixture>(fixture);
