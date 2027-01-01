using EFCore.OpenEdge.SpecificationTests.Fixtures;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core ProxyGraphUpdates specifications on OpenEdge.</summary>
public sealed class ProxyGraphUpdatesOpenEdgeTest(OpenEdgeProxyGraphUpdatesFixture fixture)
    : Microsoft.EntityFrameworkCore.ProxyGraphUpdatesTestBase<OpenEdgeProxyGraphUpdatesFixture>(fixture)
{
    protected override bool DoesLazyLoading => true;

    protected override bool DoesChangeTracking => true;

    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => OpenEdgeTestHelpers.EnlistContext(facade, transaction);
}
