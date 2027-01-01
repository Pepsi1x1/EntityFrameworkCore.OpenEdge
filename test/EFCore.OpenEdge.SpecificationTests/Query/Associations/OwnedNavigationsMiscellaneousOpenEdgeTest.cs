using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedNavigationsMiscellaneous specifications on OpenEdge.</summary>
public sealed class OwnedNavigationsMiscellaneousOpenEdgeTest(OpenEdgeOwnedNavigationsFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedNavigations.OwnedNavigationsMiscellaneousRelationalTestBase<OpenEdgeOwnedNavigationsFixture>(fixture, output);
