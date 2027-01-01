using System;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core ComplexNavigationsSharedTypeQuery specifications on OpenEdge.</summary>
public sealed class ComplexNavigationsSharedTypeQueryOpenEdgeTest : ComplexNavigationsSharedTypeQueryRelationalTestBase<OpenEdgeComplexNavigationsSharedTypeQueryFixture>
{
    /// <summary>Isolates commands from previous queries against the shared model.</summary>
    public ComplexNavigationsSharedTypeQueryOpenEdgeTest(OpenEdgeComplexNavigationsSharedTypeQueryFixture fixture)
        : base(fixture)
    {
        fixture.TestSqlLoggerFactory.Clear();
    }

    /// <inheritdoc />
    public override async Task GroupJoin_client_method_in_OrderBy(bool async)
    {
        string declaringType = $"{typeof(ComplexNavigationsQueryTestBase<>).Namespace}.ComplexNavigationsQueryTestBase<{typeof(OpenEdgeComplexNavigationsSharedTypeQueryFixture).FullName}>";
        await AssertTranslationFailedWithDetails(
            () => base.GroupJoin_client_method_in_OrderBy(async),
            CoreStrings.QueryUnableToTranslateMethod(declaringType, "ClientMethodNullableInt"));
        Assert.Empty(base.Fixture.TestSqlLoggerFactory.SqlStatements);
    }

    /// <inheritdoc />
    public override Task Join_with_result_selector_returning_queryable_throws_validation_error(bool async)
        => OpenEdgeNavigationAssertions.RejectQueryableResultAsync(
            () => base.Join_with_result_selector_returning_queryable_throws_validation_error(async),
            base.Fixture.TestSqlLoggerFactory);
}
