using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedNavigationsSetOperations specifications on OpenEdge.</summary>
public sealed class OwnedNavigationsSetOperationsOpenEdgeTest(OpenEdgeOwnedNavigationsFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedNavigations.OwnedNavigationsSetOperationsRelationalTestBase<OpenEdgeOwnedNavigationsFixture>(fixture, output);
