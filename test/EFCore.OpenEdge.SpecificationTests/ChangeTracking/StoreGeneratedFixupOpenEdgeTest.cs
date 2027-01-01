using EFCore.OpenEdge.SpecificationTests.Fixtures;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core StoreGeneratedFixup specifications on OpenEdge.</summary>
public sealed class StoreGeneratedFixupOpenEdgeTest(OpenEdgeStoreGeneratedFixupFixture fixture)
    : Microsoft.EntityFrameworkCore.StoreGeneratedFixupRelationalTestBase<OpenEdgeStoreGeneratedFixupFixture>(fixture)
{
    protected override bool EnforcesFKs => true;

    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => OpenEdgeTestHelpers.EnlistContext(facade, transaction);
}
