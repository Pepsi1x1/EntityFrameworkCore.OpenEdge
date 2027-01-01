using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestModels.GearsOfWarModel;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

internal static class OpenEdgeGearsOfWarModel
{
    internal static void ConfigureTemporalProperties(ModelBuilder modelBuilder)
    {
        // Mission durations include fractions of a millisecond and participate in tick arithmetic.
        // BIGINT preserves every tick, while the ODBC TIME mapping represents a time of day.
        modelBuilder.Entity<Mission>().Property(mission => mission.Duration).HasConversion<long>();

        // The Mission assertions compare all seven fractional digits and the original offset.
        modelBuilder.Entity<Mission>().Property(mission => mission.Timeline).HasConversion<OpenEdgeDateTimeOffsetConverter>();
    }
}
