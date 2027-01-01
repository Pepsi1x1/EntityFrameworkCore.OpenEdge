// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../EFCore-LICENSE.txt.
// Adapted from dotnet/efcore v11.0.1, GearsOfWarQueryTestBase and GearsOfWarQueryRelationalTestBase.

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.TestModels.GearsOfWarModel;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

internal static class OpenEdgeDurationAggregateAssertions
{
    internal static async Task AssertAsync(QueryAsserter queries, bool async, Func<Func<Task>, Task> assertTranslationFailed)
    {
        // The relational suite uses Duration.Ticks as an example of client evaluation.
        // OpenEdge stores these durations as BIGINT ticks, so the four original
        // aggregates must translate and agree with the in-memory results.
        await queries.AssertSum(Ticks, Ticks, async: async);
        await queries.AssertAverage(Ticks, Ticks, async: async);
        await queries.AssertMin(Ticks, Ticks, async: async);
        await queries.AssertMax(Ticks, Ticks, async: async);

        // Keep the relational contract for an equivalent opaque CLR projection.
        await assertTranslationFailed(() => queries.AssertSum(ClientTicks, Ticks, async: async));
        await assertTranslationFailed(() => queries.AssertAverage(ClientTicks, Ticks, async: async));
        await assertTranslationFailed(() => queries.AssertMin(ClientTicks, Ticks, async: async));
        await assertTranslationFailed(() => queries.AssertMax(ClientTicks, Ticks, async: async));
    }

    private static IQueryable<long> Ticks(ISetSource source)
        => source.Set<Mission>().Select(mission => mission.Duration.Ticks);

    private static IQueryable<long> ClientTicks(ISetSource source)
        => source.Set<Mission>().Select(mission => ReadTicks(mission.Duration));

    private static long ReadTicks(TimeSpan duration)
        => duration.Ticks;
}
