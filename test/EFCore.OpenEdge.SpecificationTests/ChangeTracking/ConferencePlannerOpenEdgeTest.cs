using EFCore.OpenEdge.SpecificationTests.Fixtures;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core ConferencePlanner specifications on OpenEdge.</summary>
public sealed class ConferencePlannerOpenEdgeTest(OpenEdgeConferencePlannerFixture fixture)
    : Microsoft.EntityFrameworkCore.ConferencePlannerTestBase<OpenEdgeConferencePlannerFixture>(fixture)
{
    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => OpenEdgeTestHelpers.EnlistContext(facade, transaction);
}
