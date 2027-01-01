using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core Spatial specifications on OpenEdge.</summary>
public sealed class SpatialOpenEdgeTest(OpenEdgeSpatialFixture fixture)
    : Microsoft.EntityFrameworkCore.SpatialTestBase<OpenEdgeSpatialFixture>(fixture)
{
    protected override void UseTransaction(Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade facade, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction)
        => facade.UseTransaction(transaction.GetDbTransaction());
}
