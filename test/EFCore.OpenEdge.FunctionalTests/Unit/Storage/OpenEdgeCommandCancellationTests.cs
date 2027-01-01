using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage;

/// <summary>Checks cancellation at the relational command boundary without an ODBC data source.</summary>
public sealed class OpenEdgeCommandCancellationTests
{
    /// <summary>Every command kind should propagate the caller's cancellation before opening a connection.</summary>
    [Fact]
    public async Task PreservesCancellationBeforeOpeningTheConnectionAsync()
    {
        DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline").Options;
        using DbContext context = new DbContext(options);
        IRelationalConnection connection = context.GetService<IRelationalConnection>();
        IRelationalCommand command = context.GetService<IRawSqlCommandBuilder>().Build("SELECT 1");
        RelationalCommandParameterObject arguments = new RelationalCommandParameterObject(
            connection, parameterValues: null, readerColumns: null, context, logger: null);
        CancellationToken cancelled = new CancellationToken(canceled: true);

        OperationCanceledException reader = await Assert.ThrowsAsync<OperationCanceledException>(
            () => command.ExecuteReaderAsync(arguments, cancelled));
        OperationCanceledException scalar = await Assert.ThrowsAsync<OperationCanceledException>(
            () => command.ExecuteScalarAsync(arguments, cancelled));
        OperationCanceledException write = await Assert.ThrowsAsync<OperationCanceledException>(
            () => command.ExecuteNonQueryAsync(arguments, cancelled));

        Assert.Equal(cancelled, reader.CancellationToken);
        Assert.Equal(cancelled, scalar.CancellationToken);
        Assert.Equal(cancelled, write.CancellationToken);
        Assert.Equal(ConnectionState.Closed, connection.DbConnection.State);
    }
}
