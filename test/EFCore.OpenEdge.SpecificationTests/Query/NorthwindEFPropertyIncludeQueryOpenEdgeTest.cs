using System.Threading.Tasks;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindEFPropertyIncludeQuery specifications on OpenEdge.</summary>
public sealed class NorthwindEFPropertyIncludeQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindEFPropertyIncludeQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture)
{
    /// <inheritdoc />
    public override Task Include_collection_with_last_no_orderby(bool async)
        => base.Fixture.AssertUnorderedLastAsync(() => base.Include_collection_with_last_no_orderby(async));
}
