using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedNavigationsProjection specifications on OpenEdge.</summary>
public sealed class OwnedNavigationsProjectionOpenEdgeTest(OpenEdgeOwnedNavigationsFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedNavigations.OwnedNavigationsProjectionRelationalTestBase<OpenEdgeOwnedNavigationsFixture>(fixture, output);
