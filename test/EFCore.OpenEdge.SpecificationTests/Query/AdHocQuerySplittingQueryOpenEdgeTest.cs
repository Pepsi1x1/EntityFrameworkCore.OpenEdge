using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Exercises configured and unconfigured query splitting on isolated models.</summary>
public sealed class AdHocQuerySplittingQueryOpenEdgeTest(NonSharedFixture fixture)
    : AdHocQuerySplittingQueryTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder SetQuerySplittingBehavior(
        DbContextOptionsBuilder optionsBuilder, QuerySplittingBehavior splittingBehavior)
        => optionsBuilder.ConfigureOpenEdge(provider => provider.UseQuerySplittingBehavior(splittingBehavior));

    protected override DbContextOptionsBuilder ClearQuerySplittingBehavior(DbContextOptionsBuilder optionsBuilder)
    {
        // Only shared stores select a strategy. The non-shared fixture starts with EF's unset default.
        Assert.Null(RelationalOptionsExtension.Extract(optionsBuilder.Options).QuerySplittingBehavior);
        return optionsBuilder;
    }
}
