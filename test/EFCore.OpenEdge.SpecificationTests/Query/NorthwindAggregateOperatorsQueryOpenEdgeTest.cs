// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../../EFCore-LICENSE.txt.
// Provider assertions adapted from EF Core 11.0.1 NorthwindAggregateOperatorsQuerySqlServerTest.

using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindAggregateOperatorsQuery specifications on OpenEdge.</summary>
public sealed class NorthwindAggregateOperatorsQueryOpenEdgeTest : NorthwindAggregateOperatorsQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>
{
    /// <summary>Isolates the SQL log for translation assertions.</summary>
    public NorthwindAggregateOperatorsQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
        : base(fixture)
    {
        fixture.TestSqlLoggerFactory.Clear();
    }

    /// <inheritdoc />
    public override async Task Contains_with_local_tuple_array_closure(bool async)
    {
        await AssertTranslationFailed(
            () => base.Contains_with_local_tuple_array_closure(async));
        Assert.Empty(base.Fixture.TestSqlLoggerFactory.SqlStatements);
    }

    /// <inheritdoc />
    public override async Task Contains_with_local_anonymous_type_array_closure(bool async)
    {
        await AssertTranslationFailed(
            () => base.Contains_with_local_anonymous_type_array_closure(async));
        Assert.Empty(base.Fixture.TestSqlLoggerFactory.SqlStatements);
    }

    /// <inheritdoc />
    public override async Task Contains_with_local_enumerable_inline(bool async)
    {
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => base.Contains_with_local_enumerable_inline(async));
        Assert.Equal(RelationalStrings.ConflictingTypeMappingsInferredForColumn("Value"), error.Message);
        Assert.Empty(base.Fixture.TestSqlLoggerFactory.SqlStatements);
    }

    /// <inheritdoc />
    public override async Task Contains_with_local_enumerable_inline_closure_mix(bool async)
    {
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => base.Contains_with_local_enumerable_inline_closure_mix(async));
        Assert.Equal(RelationalStrings.ConflictingTypeMappingsInferredForColumn("Value"), error.Message);
        Assert.Empty(base.Fixture.TestSqlLoggerFactory.SqlStatements);
    }
}
