using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPTGearsOfWarQuery specifications on OpenEdge.</summary>
public sealed class TPTGearsOfWarQueryOpenEdgeTest(OpenEdgeTPTGearsOfWarQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTGearsOfWarQueryRelationalTestBase<OpenEdgeTPTGearsOfWarQueryFixture>(fixture)
{
    /// <inheritdoc />
    public override Task Client_eval_followed_by_aggregate_operation(bool async)
        => OpenEdgeDurationAggregateAssertions.AssertAsync(base.QueryAsserter, async, AssertTranslationFailed);
}
