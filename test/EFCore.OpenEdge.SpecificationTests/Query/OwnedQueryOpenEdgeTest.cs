using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core OwnedQuery specifications on OpenEdge.</summary>
public sealed class OwnedQueryOpenEdgeTest(OpenEdgeOwnedQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.OwnedQueryRelationalTestBase<OpenEdgeOwnedQueryFixture>(fixture);
