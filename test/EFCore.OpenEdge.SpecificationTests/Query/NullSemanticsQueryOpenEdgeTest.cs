using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestModels.NullSemanticsModel;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Checks SQL null compensation and native relational null behavior.</summary>
public sealed class NullSemanticsQueryOpenEdgeTest(OpenEdgeNullSemanticsQueryFixture fixture)
    : NullSemanticsQueryTestBase<OpenEdgeNullSemanticsQueryFixture>(fixture)
{
    protected override NullSemanticsContext CreateContext(bool useRelationalNulls = false)
    {
        DbContextOptions options = base.Fixture.CreateOptions();
        DbContextOptionsBuilder builder = new DbContextOptionsBuilder(options);
        builder.ConfigureOpenEdge(provider => provider.UseRelationalNulls(useRelationalNulls));
        builder.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
        return new NullSemanticsContext(builder.Options);
    }
}
