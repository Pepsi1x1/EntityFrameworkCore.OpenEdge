using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedNavigationsCollection specifications on OpenEdge.</summary>
public sealed class OwnedNavigationsCollectionOpenEdgeTest(OpenEdgeOwnedNavigationsFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedNavigations.OwnedNavigationsCollectionRelationalTestBase<OpenEdgeOwnedNavigationsFixture>(fixture, output);
