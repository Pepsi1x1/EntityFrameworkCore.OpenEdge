// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../../EFCore-LICENSE.txt.
// Provider assertions adapted from EF Core 11.0.1 NorthwindSelectQuerySqlServerTest.

using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindSelectQuery specifications on OpenEdge.</summary>
public sealed class NorthwindSelectQueryOpenEdgeTest : NorthwindSelectQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>
{
    /// <summary>Isolates the SQL log for translation assertions.</summary>
    public NorthwindSelectQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
        : base(fixture)
    {
        fixture.TestSqlLoggerFactory.Clear();
    }

    /// <inheritdoc />
    public override async Task Member_binding_after_ctor_arguments_fails_with_client_eval(bool async)
    {
        await AssertTranslationFailed(
            () => base.Member_binding_after_ctor_arguments_fails_with_client_eval(async));
        Assert.Empty(base.Fixture.TestSqlLoggerFactory.SqlStatements);
    }

    /// <inheritdoc />
    public override async Task SelectMany_with_collection_being_correlated_subquery_which_references_non_mapped_properties_from_inner_and_outer_entity(bool async)
    {
        await AssertUnableToTranslateEFProperty(
            () => base.SelectMany_with_collection_being_correlated_subquery_which_references_non_mapped_properties_from_inner_and_outer_entity(async));
        Assert.Empty(base.Fixture.TestSqlLoggerFactory.SqlStatements);
    }

    /// <inheritdoc />
    public override async Task Correlated_collection_after_distinct_with_complex_projection_not_containing_original_identifier(bool async)
    {
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => base.Correlated_collection_after_distinct_with_complex_projection_not_containing_original_identifier(async));
        Assert.Equal(RelationalStrings.InsufficientInformationToIdentifyElementOfCollectionJoin, error.Message);
        Assert.Empty(base.Fixture.TestSqlLoggerFactory.SqlStatements);
    }
}
