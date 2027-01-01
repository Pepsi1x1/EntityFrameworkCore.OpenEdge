// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../../EFCore-LICENSE.txt.
// Provider assertions adapted from EF Core 11.0.1 NorthwindMiscellaneousQuerySqlServerTest.

using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindMiscellaneousQuery specifications on OpenEdge.</summary>
public sealed class NorthwindMiscellaneousQueryOpenEdgeTest
    : NorthwindMiscellaneousQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>
{
    /// <summary>Record only commands issued by the current scenario.</summary>
    public NorthwindMiscellaneousQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
        : base(fixture)
    {
        fixture.TestSqlLoggerFactory.Clear();
    }

    /// <inheritdoc />
    public override async Task Client_code_unknown_method(bool async)
    {
        string declaringType = $"{typeof(NorthwindMiscellaneousQueryTestBase<>).Namespace}.NorthwindMiscellaneousQueryTestBase<{typeof(OpenEdgeNorthwindQueryFixture).FullName}>";
        await AssertTranslationFailedWithDetails(
            () => base.Client_code_unknown_method(async),
            CoreStrings.QueryUnableToTranslateMethod(declaringType, nameof(UnknownMethod)));
        Assert.Empty(base.Fixture.TestSqlLoggerFactory.SqlStatements);
    }

    /// <inheritdoc />
    public override Task Client_code_using_instance_method_throws(bool async)
        => this.AssertRejectedAsync(() => base.Client_code_using_instance_method_throws(async),
            CoreStrings.ClientProjectionCapturingConstantInMethodInstance(this.GetType().FullName, "InstanceMethod"));

    /// <inheritdoc />
    public override Task Client_code_using_instance_in_static_method(bool async)
        => this.AssertRejectedAsync(() => base.Client_code_using_instance_in_static_method(async),
            CoreStrings.ClientProjectionCapturingConstantInMethodArgument(this.GetType().FullName, "StaticMethod"));

    /// <inheritdoc />
    public override Task Client_code_using_instance_in_anonymous_type(bool async)
        => this.AssertRejectedAsync(() => base.Client_code_using_instance_in_anonymous_type(async),
            CoreStrings.ClientProjectionCapturingConstantInTree(this.GetType().FullName));

    /// <inheritdoc />
    public override Task Entity_equality_through_subquery_composite_key(bool async)
        => this.AssertRejectedAsync(() => base.Entity_equality_through_subquery_composite_key(async),
            CoreStrings.EntityEqualityOnCompositeKeyEntitySubqueryNotSupported("==", nameof(OrderDetail)));

    /// <inheritdoc />
    public override async Task Max_on_empty_sequence_throws(bool async)
    {
        // The server returns NULL for an empty aggregate. EF must reject that
        // row during materialization of the required integer result.
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => base.Max_on_empty_sequence_throws(async));
        Assert.Contains("Nullable", error.Message);
        string command = Assert.Single(base.Fixture.TestSqlLoggerFactory.SqlStatements);
        Assert.Contains("MAX(", command);
        Assert.Contains("\"OrderID\"", command);
        Assert.Matches(@"""CustomerID"" = ""\w+""\.""CustomerID""", command);
    }

    private async Task AssertRejectedAsync(Func<Task> query, string expected)
    {
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(query);
        Assert.Equal(expected, error.Message);
        Assert.Empty(base.Fixture.TestSqlLoggerFactory.SqlStatements);
    }
}
