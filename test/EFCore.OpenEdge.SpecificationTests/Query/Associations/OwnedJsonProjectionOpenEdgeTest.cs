using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedJsonProjection specifications on OpenEdge.</summary>
public sealed class OwnedJsonProjectionOpenEdgeTest(OpenEdgeOwnedJsonFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedJson.OwnedJsonProjectionRelationalTestBase<OpenEdgeOwnedJsonFixture>(fixture, output);
