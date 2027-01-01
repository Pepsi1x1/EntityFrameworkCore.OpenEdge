using EFCore.OpenEdge.SpecificationTests.Fixtures;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core DataAnnotation specifications on OpenEdge.</summary>
public sealed class DataAnnotationOpenEdgeTest(OpenEdgeDataAnnotationFixture fixture)
    : Microsoft.EntityFrameworkCore.DataAnnotationRelationalTestBase<OpenEdgeDataAnnotationFixture>(fixture)
{
    protected override TestHelpers TestHelpers => OpenEdgeTestHelpers.Instance;

    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => OpenEdgeTestHelpers.EnlistContext(facade, transaction);
}
