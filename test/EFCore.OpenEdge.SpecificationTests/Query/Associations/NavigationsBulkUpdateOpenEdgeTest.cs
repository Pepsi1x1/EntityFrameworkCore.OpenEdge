// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../../EFCore-LICENSE.txt.
// Adapted from dotnet/efcore v11.0.1, AssociationsBulkUpdateTestBase and NavigationsBulkUpdateSqlServerTest.

using System;
using System.Data.Odbc;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore.Query.Associations;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core NavigationsBulkUpdate specifications on OpenEdge.</summary>
public sealed class NavigationsBulkUpdateOpenEdgeTest(OpenEdgeNavigationsFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.Navigations.NavigationsBulkUpdateRelationalTestBase<OpenEdgeNavigationsFixture>(fixture, output)
{
    // The navigation model has separate rows and foreign keys. A bulk delete
    // cannot remove a referenced row without first changing those references.
    /// <inheritdoc />
    public override Task Delete_entity_with_associations()
        => AssertForeignKeyViolationAsync(base.Delete_entity_with_associations);

    /// <inheritdoc />
    public override Task Delete_required_associate()
        => AssertForeignKeyViolationAsync(base.Delete_required_associate);

    /// <inheritdoc />
    public override Task Delete_optional_associate()
        => AssertForeignKeyViolationAsync(base.Delete_optional_associate);

    /// <summary>Read the arrays back in EF's rollback transaction, including updates with no matching element.</summary>
    [Theory]
    [InlineData(0, int.MinValue)]
    [InlineData(1, 99)]
    [InlineData(2, int.MaxValue)]
    [InlineData(-1, 42)]
    [InlineData(int.MaxValue, 42)]
    public Task UpdateIntegerArrayElementPreservesOtherValuesAsync(int index, int replacement)
    {
        int count = base.Fixture.Data.RootEntities.Count;
        return base.AssertUpdate(
            source => source.Set<RootEntity>(),
            root => root,
            setters => setters.SetProperty(root => root.RequiredAssociate.Ints[index], replacement),
            count,
            (before, after) =>
            {
                Assert.Equal(count, before.Count);
                Assert.Equal(before.Select(root => root.Id), after.Select(root => root.Id));
                for (int i = 0; i < before.Count; i++)
                {
                    int[] expected = [.. before[i].RequiredAssociate.Ints];
                    if (index >= 0 && index < expected.Length)
                    {
                        expected[index] = replacement;
                    }

                    Assert.Equal(expected, after[i].RequiredAssociate.Ints);
                }
            });
    }

    /// <inheritdoc />
    public override Task Update_property_on_projected_associate_with_OrderBy_Skip()
    {
        // The shared test expects three affected rows. In this model each of
        // seven roots has a distinct required associate, so Skip(1) leaves six.
        int count = base.Fixture.Data.RootEntities.Count - 1;
        const string UPDATED = "foo_updated";
        return base.AssertUpdate(
            source => source.Set<RootEntity>().Select(root => root.RequiredAssociate).OrderBy(row => row.String).Skip(1),
            row => row,
            setters => setters.SetProperty(row => row.String, UPDATED),
            count,
            (before, after) =>
            {
                Assert.Equal(count, before.Count);
                Assert.Equal(before.Select(row => row.Id), after.Select(row => row.Id));
                Assert.All(before, row => Assert.NotEqual(UPDATED, row.String));
                Assert.All(after, row => Assert.Equal(UPDATED, row.String));
            });
    }

    // EF rejects setters that replace a navigation or span multiple table
    // targets. Verify the specific failure and that no UPDATE was issued.
    /// <inheritdoc />
    public override Task Update_associate_to_parameter()
        => this.AssertInvalidSetterAsync(base.Update_associate_to_parameter);

    /// <inheritdoc />
    public override Task Update_associate_to_inline()
        => this.AssertInvalidSetterAsync(base.Update_associate_to_inline);

    /// <inheritdoc />
    public override Task Update_associate_to_inline_with_lambda()
        => this.AssertInvalidSetterAsync(base.Update_associate_to_inline_with_lambda);

    /// <inheritdoc />
    public override Task Update_associate_to_another_associate()
        => this.AssertInvalidSelectorAsync(base.Update_associate_to_another_associate);

    /// <inheritdoc />
    public override Task Update_associate_to_null()
        => this.AssertInvalidSetterAsync(base.Update_associate_to_null);

    /// <inheritdoc />
    public override Task Update_associate_to_null_with_lambda()
        => this.AssertInvalidSetterAsync(base.Update_associate_to_null_with_lambda);

    /// <inheritdoc />
    public override Task Update_associate_to_null_parameter()
        => this.AssertInvalidSetterAsync(base.Update_associate_to_null_parameter);

    /// <inheritdoc />
    public override Task Update_nested_associate_to_parameter()
        => this.AssertInvalidSetterAsync(base.Update_nested_associate_to_parameter);

    /// <inheritdoc />
    public override Task Update_nested_associate_to_inline_with_lambda()
        => this.AssertInvalidSetterAsync(base.Update_nested_associate_to_inline_with_lambda);

    /// <inheritdoc />
    public override Task Update_nested_associate_to_another_nested_associate()
        => this.AssertInvalidSelectorAsync(base.Update_nested_associate_to_another_nested_associate);

    /// <inheritdoc />
    public override Task Update_nested_collection_to_parameter()
        => this.AssertInvalidSetterAsync(base.Update_nested_collection_to_parameter);

    /// <inheritdoc />
    public override Task Update_nested_collection_to_inline_with_lambda()
        => this.AssertInvalidSetterAsync(base.Update_nested_collection_to_inline_with_lambda);

    /// <inheritdoc />
    public override Task Update_nested_collection_to_another_nested_collection()
        => this.AssertInvalidSelectorAsync(base.Update_nested_collection_to_another_nested_collection);

    /// <inheritdoc />
    public override Task Update_collection_to_parameter()
        => this.AssertInvalidSetterAsync(base.Update_collection_to_parameter);

    /// <inheritdoc />
    public override Task Update_collection_referencing_the_original_collection()
        => this.AssertInvalidSetterAsync(base.Update_collection_referencing_the_original_collection);

    /// <inheritdoc />
    public override Task Update_primitive_collection_to_another_collection()
        => this.AssertInvalidSelectorAsync(base.Update_primitive_collection_to_another_collection);

    /// <inheritdoc />
    public override Task Update_inside_structural_collection()
        => this.AssertInvalidSetterAsync(base.Update_inside_structural_collection);

    /// <inheritdoc />
    public override Task Update_multiple_properties_inside_associates_and_on_entity_type()
        => this.AssertInvalidSelectorAsync(base.Update_multiple_properties_inside_associates_and_on_entity_type);

    /// <inheritdoc />
    public override Task Update_multiple_projected_associates_via_anonymous_type()
        => this.AssertRejectedUpdateAsync<InvalidOperationException>(base.Update_multiple_projected_associates_via_anonymous_type,
            "Multiple 'SetProperty' invocations refer to different tables");

    private static async Task AssertForeignKeyViolationAsync(Func<Task> execute)
    {
        OdbcException violation = await Assert.ThrowsAsync<OdbcException>(execute);
        Assert.Contains(violation.Errors.Cast<OdbcError>(),
            error => error.SQLState == "23000" && error.Message.Contains("(17147)", StringComparison.Ordinal));
    }

    private Task AssertInvalidSetterAsync(Func<Task> execute)
        => this.AssertRejectedUpdateAsync<InvalidOperationException>(execute, "does not represent a valid property to be set");

    private Task AssertInvalidSelectorAsync(Func<Task> execute)
        => this.AssertRejectedUpdateAsync<ArgumentException>(execute, "TransparentIdentifier");

    private async Task AssertRejectedUpdateAsync<TInner>(Func<Task> execute, string detail) where TInner : Exception
    {
        InvalidOperationException failure = await Assert.ThrowsAsync<InvalidOperationException>(execute);
        Assert.Contains("ExecuteUpdate", failure.Message);
        Assert.Contains("could not be translated", failure.Message);
        TInner cause = Assert.IsType<TInner>(failure.InnerException);
        Assert.Contains(detail, cause.Message);
        base.AssertExecuteUpdateSql();
    }
}
