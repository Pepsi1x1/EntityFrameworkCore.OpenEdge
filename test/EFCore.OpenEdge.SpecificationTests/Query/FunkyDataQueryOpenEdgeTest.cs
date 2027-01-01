using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core FunkyDataQuery specifications on OpenEdge.</summary>
public sealed class FunkyDataQueryOpenEdgeTest(OpenEdgeFunkyDataQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.FunkyDataQueryTestBase<OpenEdgeFunkyDataQueryFixture>(fixture);
