// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../EFCore-LICENSE.txt.
// Scalar cases adapted from dotnet/efcore v11.0.1, test/EFCore.Relational.Specification.Tests/CommandInterceptionTestBase.cs.

using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Exercises command interception on the OpenEdge provider.</summary>
public sealed class CommandInterceptionOpenEdgeTest(OpenEdgeInterceptionFixture fixture)
    : CommandInterceptionTestBase(fixture), IClassFixture<OpenEdgeInterceptionFixture>
{
    // The upstream scalar commands are raw SQL. OpenEdge requires a row source even for constants.
    private const string ORIGINAL_SQL = "SELECT 1 FROM SYSPROGRESS.SYSCALCTABLE";
    private const string REPLACEMENT_SQL = "SELECT 2 FROM SYSPROGRESS.SYSCALCTABLE";

    /// <inheritdoc />
    public override Task Intercept_scalar_passively(bool async, bool inject)
        => this.AssertScalarAsync<PassiveScalarCommandInterceptor>(async, inject, ORIGINAL_SQL, 1);

    /// <inheritdoc />
    public override Task Intercept_scalar_to_mutate_command(bool async, bool inject)
        => this.AssertScalarAsync<MutateOnExecutionInterceptor>(async, inject, REPLACEMENT_SQL, 2);

    /// <inheritdoc />
    public override Task Intercept_CommandInitialized_to_mutate_scalar_command(bool async, bool inject)
        => this.AssertScalarAsync<MutateOnInitializationInterceptor>(async, inject, REPLACEMENT_SQL, 2);

    /// <inheritdoc />
    public override Task Intercept_scalar_to_replace_execution(bool async, bool inject)
        => this.AssertScalarAsync<ReplaceExecutionInterceptor>(async, inject, ORIGINAL_SQL, 2);

    /// <inheritdoc />
    public override Task Intercept_scalar_to_replace_result(bool async, bool inject)
        => this.AssertScalarAsync<ResultReplacingScalarCommandInterceptor>(
            async, inject, ORIGINAL_SQL, ResultReplacingScalarCommandInterceptor.InterceptedResult);

    /// <inheritdoc />
    public override async Task Intercept_scalar_with_one_app_and_one_injected_interceptor(bool async)
    {
        ResultReplacingScalarCommandInterceptor application = new ResultReplacingScalarCommandInterceptor();
        MutateOnExecutionInterceptor injected = new MutateOnExecutionInterceptor();
        using UniverseContext context = await base.CreateContextAsync(application, injected);
        await AssertCompositeScalarAsync(context, async);
    }

    /// <inheritdoc />
    public override async Task Intercept_scalar_with_two_injected_interceptors(bool async)
    {
        MutateOnExecutionInterceptor first = new MutateOnExecutionInterceptor();
        ResultReplacingScalarCommandInterceptor second = new ResultReplacingScalarCommandInterceptor();
        using UniverseContext context = await base.CreateContextAsync(null!, first, second);
        await AssertCompositeScalarAsync(context, async);
    }

    /// <inheritdoc />
    public override async Task Intercept_scalar_with_explicitly_composed_app_interceptor(bool async)
    {
        IInterceptor[] application = [new MutateOnExecutionInterceptor(), new ResultReplacingScalarCommandInterceptor()];
        using UniverseContext context = await base.CreateContextAsync(application);
        await AssertCompositeScalarAsync(context, async);
    }

    private async Task AssertScalarAsync<TInterceptor>(bool useAsync, bool inject, string expectedSql, object expectedResult)
        where TInterceptor : CommandInterceptorBase, new()
    {
        (DbContext context, TInterceptor interceptor) = await base.CreateContextAsync<TInterceptor>(inject);
        using (context)
        {
            using ITestDiagnosticListener listener = base.Fixture.SubscribeToDiagnosticListener(context.ContextId);
            object? result = await ExecuteScalarAsync(context, useAsync);
            if (expectedResult is int)
            {
                result = Convert.ToInt32(result);
            }

            Assert.Equal(expectedResult, result);
            AssertNormalOutcome(context, interceptor, useAsync, CommandSource.Unknown);
            AssertSql(expectedSql, interceptor.CommandText);
            AssertExecutedEvents(listener);
        }
    }

    private static async Task AssertCompositeScalarAsync(UniverseContext context, bool useAsync)
    {
        object? result = await ExecuteScalarAsync(context, useAsync);
        Assert.Equal(ResultReplacingScalarCommandInterceptor.InterceptedResult, result);
    }

    private static async Task<object?> ExecuteScalarAsync(DbContext context, bool useAsync)
    {
        IRelationalCommandBuilderFactory factory = context.GetService<IRelationalCommandBuilderFactory>();
        IRelationalCommand command = factory.Create().Append(ORIGINAL_SQL).Build();
        IRelationalConnection connection = context.GetService<IRelationalConnection>();
        IRelationalCommandDiagnosticsLogger logger = context.GetService<IRelationalCommandDiagnosticsLogger>();
        RelationalCommandParameterObject parameters = new RelationalCommandParameterObject(connection, null, null, context, logger);
        return useAsync
            ? await command.ExecuteScalarAsync(parameters, TestContext.Current.CancellationToken)
            : command.ExecuteScalar(parameters);
    }

    // Deriving from EF's interceptor retains its assertions about command IDs, events and sync/async dispatch.
    private sealed class MutateOnExecutionInterceptor : PassiveScalarCommandInterceptor
    {
        /// <inheritdoc />
        public override InterceptionResult<object> ScalarExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
        {
            command.CommandText = REPLACEMENT_SQL;
            return base.ScalarExecuting(command, eventData, result);
        }

        /// <inheritdoc />
        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<object> result,
            CancellationToken cancellationToken = default)
        {
            command.CommandText = REPLACEMENT_SQL;
            return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed class MutateOnInitializationInterceptor : PassiveScalarCommandInterceptor
    {
        /// <inheritdoc />
        public override DbCommand CommandInitialized(CommandEndEventData eventData, DbCommand result)
        {
            result.CommandText = REPLACEMENT_SQL;
            return base.CommandInitialized(eventData, result);
        }
    }

    private sealed class ReplaceExecutionInterceptor : PassiveScalarCommandInterceptor
    {
        /// <inheritdoc />
        public override InterceptionResult<object> ScalarExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
        {
            base.ScalarExecuting(command, eventData, result);
            using DbCommand replacement = CreateReplacement(command);
            object? value = replacement.ExecuteScalar();
            return InterceptionResult<object>.SuppressWithResult(value!);
        }

        /// <inheritdoc />
        public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<object> result,
            CancellationToken cancellationToken = default)
        {
            await base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
            await using DbCommand replacement = CreateReplacement(command);
            object? value = await replacement.ExecuteScalarAsync(cancellationToken);
            return InterceptionResult<object>.SuppressWithResult(value!);
        }

        private static DbCommand CreateReplacement(DbCommand original)
        {
            DbCommand replacement = original.Connection!.CreateCommand();
            replacement.CommandText = REPLACEMENT_SQL;
            return replacement;
        }
    }
}
