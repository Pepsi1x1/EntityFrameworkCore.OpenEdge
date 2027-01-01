using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage;

/// <summary>Exercises the registered EF diagnostics and interceptor pipeline without opening an ODBC connection.</summary>
public sealed class MigrationCommandInterceptionTests
{
    /// <summary>Zero-row comment operations still reach application interceptors and EF's completed command log.</summary>
    [Theory]
    [InlineData("-- I <3 DDL")]
    [InlineData(" /* A note */;\n")]
    [InlineData(" -- First\r\n /* second */ -- third")]
    public async Task StandaloneMigrationCommentsRemainObservableAsync(string sql)
    {
        SqlCapturingInterceptor capture = new SqlCapturingInterceptor();
        List<string> logs = new List<string>();
        DbContextOptions options = new DbContextOptionsBuilder()
            .UseOpenEdge("DSN=Offline")
            .AddInterceptors(capture)
            .LogTo(logs.Add, [RelationalEventId.CommandExecuted], options: DbContextLoggerOptions.None)
            .Options;
        using DbContext context = new DbContext(options);
        IRelationalConnection connection = context.GetService<IRelationalConnection>();
        IRelationalCommandDiagnosticsLogger logger = context.GetService<IRelationalCommandDiagnosticsLogger>();
        using DbCommand command = connection.DbConnection.CreateCommand();
        command.CommandText = sql;
        DateTimeOffset start = DateTimeOffset.UtcNow;
        Guid id = Guid.NewGuid();
        InterceptionResult<int> sync = logger.CommandNonQueryExecuting(
            connection, command, sql, context, id, connection.ConnectionId, start, CommandSource.Migrations);
        Assert.True(sync.HasResult);
        Assert.Equal(0, sync.Result);
        logger.CommandNonQueryExecuted(
            connection, command, sql, context, id, connection.ConnectionId, sync.Result, start, TimeSpan.Zero, CommandSource.Migrations);

        Guid asyncId = Guid.NewGuid();
        InterceptionResult<int> asynchronous = await logger.CommandNonQueryExecutingAsync(
            connection, command, sql, context, asyncId, connection.ConnectionId, start, CommandSource.Migrations);
        Assert.True(asynchronous.HasResult);
        Assert.Equal(0, asynchronous.Result);
        await logger.CommandNonQueryExecutedAsync(connection, command, sql, context, asyncId, connection.ConnectionId,
            asynchronous.Result, start, TimeSpan.Zero, CommandSource.Migrations);

        Assert.Equal([sql, sql], capture.CapturedSql);
        string loggedComment = sql.Trim();
        Assert.Collection(logs, first => Assert.Contains(loggedComment, first), second => Assert.Contains(loggedComment, second));
        Assert.Equal(ConnectionState.Closed, connection.DbConnection.State);
    }

    /// <summary>The provider intercepts comments even when no application logger or interceptor is configured.</summary>
    [Fact]
    public void CommentsDoNotDependOnApplicationDiagnostics()
    {
        DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline").Options;
        using DbContext context = new DbContext(options);
        IRelationalConnection connection = context.GetService<IRelationalConnection>();
        IRelationalCommandDiagnosticsLogger logger = context.GetService<IRelationalCommandDiagnosticsLogger>();
        using DbCommand command = connection.DbConnection.CreateCommand();
        command.CommandText = "-- comment";
        DateTimeOffset start = DateTimeOffset.UtcNow;
        Guid id = Guid.NewGuid();
        Assert.True(logger.ShouldLogCommandExecute(start));
        InterceptionResult<int> result = logger.CommandNonQueryExecuting(
            connection, command, command.CommandText, context, id, connection.ConnectionId, start, CommandSource.Migrations);
        Assert.True(result.HasResult);
        Assert.Equal(0, result.Result);
    }

    /// <summary>Normal commands, incomplete comments and non-migration SQL keep their normal driver behavior.</summary>
    [Theory]
    [InlineData(CommandSource.Migrations, "/* start */ UPDATE Items SET Name = '-- text'")]
    [InlineData(CommandSource.Migrations, "-- explanation\r\nDELETE FROM Items")]
    [InlineData(CommandSource.Migrations, "-- header\n /* unfinished")]
    [InlineData(CommandSource.Migrations, "/* outer /* inner */")]
    [InlineData(CommandSource.Migrations, "/*/")]
    [InlineData(CommandSource.ExecuteSqlRaw, "-- standalone")]
    [InlineData(CommandSource.SaveChanges, "/* another comment */")]
    public async Task ExecutableOrNonMigrationSqlReachesDriverAsync(CommandSource source, string sql)
    {
        DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline").Options;
        using DbContext context = new DbContext(options);
        IRelationalConnection connection = context.GetService<IRelationalConnection>();
        IRelationalCommandDiagnosticsLogger logger = context.GetService<IRelationalCommandDiagnosticsLogger>();
        using DbCommand command = connection.DbConnection.CreateCommand();
        command.CommandText = sql;
        DateTimeOffset start = DateTimeOffset.UtcNow;
        Guid id = Guid.NewGuid();
        InterceptionResult<int> sync = logger.CommandNonQueryExecuting(
            connection, command, sql, context, id, connection.ConnectionId, start, source);
        InterceptionResult<int> asynchronous = await logger.CommandNonQueryExecutingAsync(
            connection, command, sql, context, id, connection.ConnectionId, start, source);

        Assert.False(sync.HasResult);
        Assert.False(asynchronous.HasResult);
        Assert.Equal(sql, command.CommandText);
    }
}
