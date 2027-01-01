using EFCore.OpenEdge.SpecificationTests.Fixtures;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core WithConstructors specifications on OpenEdge.</summary>
public sealed class WithConstructorsOpenEdgeTest(OpenEdgeWithConstructorsFixture fixture)
    : WithConstructorsTestBase<OpenEdgeWithConstructorsFixture>(fixture)
{
    // BlogQuery is protected on the upstream test class, outside the fixture's scope.
    internal static void ConfigureBlogQuery(ModelBuilder modelBuilder)
        => modelBuilder.Entity<BlogQuery>().ToSqlQuery("SELECT \"Title\", \"MonthlyRevenue\" FROM \"Blog\"");

    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => OpenEdgeTestHelpers.EnlistContext(facade, transaction);
}
