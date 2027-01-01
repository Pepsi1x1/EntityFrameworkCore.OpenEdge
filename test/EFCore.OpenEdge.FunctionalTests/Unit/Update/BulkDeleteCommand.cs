using System;
using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Linq;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update;

/// <summary>Supplies principal IDs to the provider and records each statement's positional bindings.</summary>
internal sealed class BulkDeleteCommand : DbCommand
{
    private readonly OdbcCommand parameters = new OdbcCommand();

    internal BulkDeleteCommand(BulkDeleteConnection connection) => this.DbConnection = connection;

    public override string CommandText { get; set; }
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; } = CommandType.Text;
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    protected override DbConnection DbConnection { get; set; }
    protected override DbTransaction DbTransaction { get; set; }
    protected override DbParameterCollection DbParameterCollection => this.parameters.Parameters;
    protected override DbParameter CreateDbParameter() => new OdbcParameter();
    public override void Cancel() => throw new NotSupportedException();
    public override void Prepare() => throw new NotSupportedException();
    public override object ExecuteScalar() => throw new NotSupportedException();

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
    {
        BulkDeleteConnection connection = this.Record();
        using DataTable keys = new DataTable();
        keys.Columns.Add("Id", typeof(int));
        int start = connection.ChangeKeyOnCommand == connection.Commands.Count ? 101 : 100;
        for (int i = 0; i < connection.CapturedRows; i++)
        {
            keys.Rows.Add(start + i);
        }

        return keys.CreateDataReader();
    }

    public override int ExecuteNonQuery()
    {
        BulkDeleteConnection connection = this.Record();
        connection.AfterWrite?.Invoke();
        return this.CommandText.StartsWith("DELETE FROM \"PUB\".\"Parents\"", StringComparison.Ordinal)
            ? connection.AffectedRows
            : 12;
    }

    private BulkDeleteConnection Record()
    {
        BulkDeleteConnection connection = (BulkDeleteConnection)this.DbConnection;
        if (this.DbTransaction?.Connection != connection)
        {
            throw new InvalidOperationException("A bulk cascade command escaped the transaction.");
        }

        object[] values = this.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray();
        connection.Commands.Add((this.CommandText, values));
        return connection;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.parameters.Dispose();
        }

        base.Dispose(disposing);
    }
}
