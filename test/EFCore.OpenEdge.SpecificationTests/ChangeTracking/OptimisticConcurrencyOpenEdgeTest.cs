using EFCore.OpenEdge.SpecificationTests.Fixtures;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Executes the upstream relational optimistic concurrency scenarios.</summary>
public sealed class OptimisticConcurrencyOpenEdgeTest(OpenEdgeConcurrencyFixture fixture)
    : OptimisticConcurrencyRelationalTestBase<OpenEdgeConcurrencyFixture, byte[]>(fixture)
{
    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => OpenEdgeTestHelpers.EnlistContext(facade, transaction);
}
