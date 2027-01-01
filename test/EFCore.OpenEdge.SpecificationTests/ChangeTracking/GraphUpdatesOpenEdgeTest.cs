using EFCore.OpenEdge.SpecificationTests.Fixtures;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core GraphUpdates specifications on OpenEdge.</summary>
public sealed class GraphUpdatesOpenEdgeTest(OpenEdgeGraphUpdatesFixture fixture)
    : Microsoft.EntityFrameworkCore.GraphUpdatesTestBase<OpenEdgeGraphUpdatesFixture>(fixture)
{
    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => OpenEdgeTestHelpers.EnlistContext(facade, transaction);
}
