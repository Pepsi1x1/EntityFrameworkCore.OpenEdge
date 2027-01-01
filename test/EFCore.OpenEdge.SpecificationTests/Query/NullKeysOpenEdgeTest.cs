using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NullKeys specifications on OpenEdge.</summary>
public sealed class NullKeysOpenEdgeTest(OpenEdgeNullKeysFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NullKeysTestBase<OpenEdgeNullKeysFixture>(fixture);
