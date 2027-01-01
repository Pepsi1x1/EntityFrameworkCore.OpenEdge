namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core QueryNoClientEval specifications on OpenEdge.</summary>
public sealed class QueryNoClientEvalOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.QueryNoClientEvalTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
