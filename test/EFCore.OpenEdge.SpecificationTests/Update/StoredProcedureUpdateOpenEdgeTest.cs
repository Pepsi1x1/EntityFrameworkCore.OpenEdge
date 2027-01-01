using System;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Update;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.Update;

/// <summary>Runs the EF Core mutation tests against OpenEdge SQL Java stored procedures.</summary>
public sealed class StoredProcedureUpdateOpenEdgeTest(NonSharedFixture fixture)
    : StoredProcedureUpdateScenarios(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override void ConfigureStoreGeneratedConcurrencyToken(EntityTypeBuilder entityTypeBuilder, string propertyName)
    {
        entityTypeBuilder.Property<int>(propertyName)
            .IsConcurrencyToken()
            .ValueGeneratedOnAddOrUpdate()
            .HasDefaultValue(1);
    }

    protected override ContextFactory<TContext> CreateContextFactory<TContext>(
        Action<ModelBuilder>? onModelCreating = null,
        Action<DbContextOptionsBuilder>? onConfiguring = null,
        Func<IServiceCollection, IServiceCollection>? addServices = null,
        Action<ModelConfigurationBuilder>? configureConventions = null,
        Func<string, bool>? shouldLogCategory = null,
        Func<TestStore>? createTestStore = null,
        bool usePooling = true,
        bool useServiceProvider = true,
        bool skipValidation = false)
    {
        return base.CreateContextFactory<TContext>(ConfigureModel, onConfiguring, addServices, configureConventions,
            shouldLogCategory, createTestStore, usePooling, useServiceProvider, skipValidation);

        void ConfigureModel(ModelBuilder builder)
        {
            onModelCreating?.Invoke(builder);

            // Insert procedures allocate the actual keys. A permanent client-side sequence
            // value would prevent EF from requesting the generated key from the procedure.
            foreach (IMutableEntityType entity in builder.Model.GetEntityTypes())
            {
                if (entity.GetInsertStoredProcedure() != null && entity.FindProperty("Id") is IMutableProperty key)
                {
                    builder.Entity(key.DeclaringType.ClrType).Property<int>(key.Name)
                        .ValueGeneratedOnAdd()
                        .HasValueGeneratorFactory<TemporaryNumberValueGeneratorFactory>();
                }
            }

            // The inherited procedure names for this entity exceed OpenEdge's 32-character limit.
            IMutableEntityType? type = builder.Model.FindEntityType(typeof(EntityWithAdditionalProperty));
            if (type?.GetInsertStoredProcedure() is IMutableStoredProcedure insert)
            {
                insert.Name = "Property_Insert";
            }

            if (type?.GetUpdateStoredProcedure() is IMutableStoredProcedure update)
            {
                update.Name = "Property_Update";
            }
        }
    }

    protected override Task CreateStoredProcedures(DbContext context, string createSprocSql)
    {
        // Both DDL and the Java statements inside the procedure must address this fixture's owner.
        string? owner = context.Model.GetDefaultSchema();
        if (owner == null || !owner.StartsWith("EFSPEC_", StringComparison.Ordinal)
            || owner.Length != 27 || !owner.Skip(7).All(char.IsAsciiHexDigit))
        {
            throw new InvalidOperationException("The OpenEdge procedures require a dedicated specification schema.");
        }

        string sql = createSprocSql.Replace("__OWNER__", owner, StringComparison.Ordinal);
        return base.CreateStoredProcedures(context, sql);
    }

    /// <inheritdoc />
    public override Task Insert_with_output_parameter(bool async)
        => base.Execute_Insert_with_output_parameter(async, OpenEdgeProcedureSql.InsertOutput);

    /// <inheritdoc />
    public override Task Insert_twice_with_output_parameter(bool async)
        => base.Execute_Insert_twice_with_output_parameter(async, OpenEdgeProcedureSql.InsertOutput);

    /// <inheritdoc />
    public override Task Insert_with_result_column(bool async)
        => base.Execute_Insert_with_result_column(async, OpenEdgeProcedureSql.InsertResult);

    /// <inheritdoc />
    public override Task Insert_with_two_result_columns(bool async)
        => base.Execute_Insert_with_two_result_columns(async, OpenEdgeProcedureSql.InsertTwoResults);

    /// <inheritdoc />
    public override Task Insert_with_output_parameter_and_result_column(bool async)
        => base.Execute_Insert_with_output_parameter_and_result_column(async, OpenEdgeProcedureSql.InsertOutputAndResult);

    /// <inheritdoc />
    public override Task Update(bool async)
        => base.Execute_Update(async, OpenEdgeProcedureSql.Update);

    /// <inheritdoc />
    public override Task Update_partial(bool async)
        => base.Execute_Update_partial(async, OpenEdgeProcedureSql.UpdatePartial);

    /// <inheritdoc />
    public override Task Update_with_output_parameter_and_rows_affected_result_column(bool async)
        => base.Execute_Update_with_output_parameter_and_rows_affected_result_column(async, OpenEdgeProcedureSql.UpdateOutputAndCount);

    /// <inheritdoc />
    public override Task Update_with_output_parameter_and_rows_affected_result_column_concurrency_failure(bool async)
        => base.Execute_Update_with_output_parameter_and_rows_affected_result_column_concurrency_failure(async, OpenEdgeProcedureSql.UpdateOutputAndCount);

    /// <inheritdoc />
    public override Task Delete(bool async)
        => base.Execute_Delete(async, OpenEdgeProcedureSql.Delete);

    /// <inheritdoc />
    public override Task Delete_and_insert(bool async)
        => base.Execute_Delete_and_insert(async, OpenEdgeProcedureSql.DeleteAndInsert);

    /// <inheritdoc />
    public override Task Rows_affected_parameter(bool async)
        => base.Execute_Rows_affected_parameter(async, OpenEdgeProcedureSql.UpdateCountOutput);

    /// <inheritdoc />
    public override Task Rows_affected_parameter_and_concurrency_failure(bool async)
        => base.Execute_Rows_affected_parameter_and_concurrency_failure(async, OpenEdgeProcedureSql.UpdateCountOutput);

    /// <inheritdoc />
    public override Task Rows_affected_result_column(bool async)
        => base.Execute_Rows_affected_result_column(async, OpenEdgeProcedureSql.UpdateCountResult);

    /// <inheritdoc />
    public override Task Rows_affected_result_column_and_concurrency_failure(bool async)
        => base.Execute_Rows_affected_result_column_and_concurrency_failure(async, OpenEdgeProcedureSql.UpdateCountResult);

    // OpenEdge exposes the affected count as an OUT parameter. The EF return-value
    // mapping must be rejected by the provider before it reaches the ODBC driver.
    /// <inheritdoc />
    public override Task Rows_affected_return_value(bool async)
        => base.Execute_Rows_affected_return_value(async, OpenEdgeProcedureSql.UpdateCountOutput);

    /// <inheritdoc />
    public override Task Rows_affected_return_value_and_concurrency_failure(bool async)
        => base.Execute_Rows_affected_return_value_and_concurrency_failure(async, OpenEdgeProcedureSql.UpdateCountOutput);

    /// <inheritdoc />
    public override Task Store_generated_concurrency_token_as_in_out_parameter(bool async)
        => base.Execute_Store_generated_concurrency_token_as_in_out_parameter(async, OpenEdgeProcedureSql.UpdateVersion);

    /// <inheritdoc />
    public override Task Store_generated_concurrency_token_as_two_parameters(bool async)
        => base.Execute_Store_generated_concurrency_token_as_two_parameters(async, OpenEdgeProcedureSql.UpdateVersionSeparate);

    /// <inheritdoc />
    public override Task User_managed_concurrency_token(bool async)
        => base.Execute_User_managed_concurrency_token(async, OpenEdgeProcedureSql.UpdateUserVersion);

    /// <inheritdoc />
    public override Task Original_and_current_value_on_non_concurrency_token(bool async)
        => base.Execute_Original_and_current_value_on_non_concurrency_token(async, OpenEdgeProcedureSql.UpdateWithOriginal);

    /// <inheritdoc />
    public override Task Input_or_output_parameter_with_input(bool async)
        => base.Execute_Input_or_output_parameter_with_input(async, OpenEdgeProcedureSql.InsertDefault);

    /// <inheritdoc />
    public override Task Input_or_output_parameter_with_output(bool async)
        => base.Execute_Input_or_output_parameter_with_output(async, OpenEdgeProcedureSql.InsertDefault);

    /// <inheritdoc />
    public override Task Tph(bool async)
        => base.Execute_Tph(async, OpenEdgeProcedureSql.InsertTph);

    /// <inheritdoc />
    public override Task Tpt(bool async)
        => base.Execute_Tpt(async, OpenEdgeProcedureSql.InsertTpt);

    /// <inheritdoc />
    public override Task Tpt_mixed_sproc_and_non_sproc(bool async)
        => base.Execute_Tpt_mixed_sproc_and_non_sproc(async, OpenEdgeProcedureSql.InsertParent);

    /// <inheritdoc />
    public override Task Tpc(bool async)
        => base.Execute_Tpc(async, OpenEdgeProcedureSql.InsertTpc);

    /// <inheritdoc />
    public override Task Non_sproc_followed_by_sproc_commands_in_the_same_batch(bool async)
        => base.Execute_Non_sproc_followed_by_sproc_commands_in_the_same_batch(async, OpenEdgeProcedureSql.InsertAdditional);
}
