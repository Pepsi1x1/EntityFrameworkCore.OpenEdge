using System;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration;

/// <summary>Checks SQL calendar arithmetic against the CLR at month boundaries.</summary>
[Collection("OpenEdge database")]
public sealed class DateTimeMonthAdditionTests : OpenEdgeTestBase
{
    /// <summary>The source day is preserved when possible, including the time of day and milliseconds.</summary>
    [Theory]
    [InlineData(1996, 9, 30, 1)]
    [InlineData(2023, 1, 31, 1)]
    [InlineData(2024, 1, 31, 1)]
    [InlineData(2024, 2, 29, 1)]
    [InlineData(2024, 3, 31, -1)]
    [InlineData(2024, 2, 29, -12)]
    public async Task ClampsOnlyWhenTheTargetMonthIsShorterAsync(int year, int month, int day, int months)
    {
        await using StorageContext context = new StorageContext(base.CreateOptionsBuilder<StorageContext>().Options);
        DateTime timestamp = new DateTime(year, month, day, 23, 45, 56, 789);
        // OpenEdge does not allow parameter markers in the SELECT list. Move
        // from a fixed server timestamp to each source date in whole days.
        int days = (timestamp.Date - new DateTime(2000, 1, 1)).Days;
        DateTime result = await context.Database.SqlQueryRaw<DateTime>(
                "SELECT CAST('2000-01-01 23:45:56.789' AS TIMESTAMP) AS \"Value\" FROM SYSPROGRESS.SYSCALCTABLE")
            .Select(value => value.AddDays(days))
            .Select(value => value.AddMonths(months))
            .SingleAsync();

        Assert.Equal(timestamp.AddMonths(months), result);
    }
}
