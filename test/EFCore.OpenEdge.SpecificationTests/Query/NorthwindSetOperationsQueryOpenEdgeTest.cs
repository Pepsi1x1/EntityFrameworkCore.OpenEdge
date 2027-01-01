// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../../EFCore-LICENSE.txt.
// Provider assertions adapted from EF Core 11.0.1 NorthwindSetOperationsQuerySqlServerTest.

using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindSetOperationsQuery specifications on OpenEdge.</summary>
public sealed class NorthwindSetOperationsQueryOpenEdgeTest : NorthwindSetOperationsQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>
{
    /// <summary>Isolates the SQL log for translation assertions.</summary>
    public NorthwindSetOperationsQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
        : base(fixture)
    {
        fixture.TestSqlLoggerFactory.Clear();
    }

    /// <inheritdoc />
    public override async Task Client_eval_Union_FirstOrDefault(bool async)
    {
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => base.Client_eval_Union_FirstOrDefault(async));
        Assert.Equal(RelationalStrings.SetOperationsNotAllowedAfterClientEvaluation, error.Message);
        Assert.Empty(base.Fixture.TestSqlLoggerFactory.SqlStatements);
    }
}
