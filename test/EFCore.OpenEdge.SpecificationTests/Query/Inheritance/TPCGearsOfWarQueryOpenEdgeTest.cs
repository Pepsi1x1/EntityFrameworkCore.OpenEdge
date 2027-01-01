using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPCGearsOfWarQuery specifications on OpenEdge.</summary>
public sealed class TPCGearsOfWarQueryOpenEdgeTest(OpenEdgeTPCGearsOfWarQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCGearsOfWarQueryRelationalTestBase<OpenEdgeTPCGearsOfWarQueryFixture>(fixture)
{
    /// <inheritdoc />
    public override Task Client_eval_followed_by_aggregate_operation(bool async)
        => OpenEdgeDurationAggregateAssertions.AssertAsync(base.QueryAsserter, async, AssertTranslationFailed);
}
