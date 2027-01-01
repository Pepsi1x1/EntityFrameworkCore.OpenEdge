using System;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore.TestModels.GearsOfWarModel;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core GearsOfWarQuery specifications on OpenEdge.</summary>
public sealed class GearsOfWarQueryOpenEdgeTest(OpenEdgeGearsOfWarQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.GearsOfWarQueryRelationalTestBase<OpenEdgeGearsOfWarQueryFixture>(fixture)
{
    /// <inheritdoc />
    public override Task Client_eval_followed_by_aggregate_operation(bool async)
        => OpenEdgeDurationAggregateAssertions.AssertAsync(base.QueryAsserter, async, AssertTranslationFailed);

    /// <summary>Duration components retain sign and precision when a subtraction spans several days.</summary>
    [Fact]
    public void DurationComponentsPreserveNegativeSubsecondValues()
    {
        using GearsOfWarContext context = base.CreateContext();
        Mission source = GearsOfWarData.CreateMissions().Single(mission => mission.Id == 4);
        TimeSpan adjustment = new TimeSpan(2, 3, 4, 5, 678);
        TimeSpan expected = source.Duration - adjustment;

        TimeSpan[] matches = context.Missions
            .Where(mission => mission.Id == source.Id)
            .Select(mission => mission.Duration - adjustment)
            .Where(duration => duration.Hours == expected.Hours && duration.Minutes == expected.Minutes
                && duration.Seconds == expected.Seconds && duration.Milliseconds == expected.Milliseconds)
            .ToArray();

        TimeSpan actual = Assert.Single(matches);
        Assert.Equal(expected, actual);
    }
}
