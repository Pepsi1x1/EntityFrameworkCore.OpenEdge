using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update;

/// <summary>Records the actual provider command sequence without opening an ODBC connection.</summary>
internal sealed class BulkDeleteConnection(int capturedRows) : DbConnection
{
    private ConnectionState state;

    internal int CapturedRows { get; } = capturedRows;
    internal int AffectedRows { get; init; } = capturedRows;
    internal List<(string Sql, object[] Parameters)> Commands { get; } = [];
    internal bool Committed { get; set; }
    internal bool RolledBack { get; set; }
    internal Action AfterWrite { get; init; }
    internal int ChangeKeyOnCommand { get; init; }

    public override string ConnectionString { get; set; } = "DSN=Offline";
    public override string Database => "Offline";
    public override string DataSource => "Offline";
    public override string ServerVersion => "12.8";
    public override ConnectionState State => this.state;
    public override void Open() => this.state = ConnectionState.Open;
    public override void Close() => this.state = ConnectionState.Closed;
    public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
    protected override DbCommand CreateDbCommand() => new BulkDeleteCommand(this);
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
        => new BulkDeleteTransaction(this, isolationLevel);
}
