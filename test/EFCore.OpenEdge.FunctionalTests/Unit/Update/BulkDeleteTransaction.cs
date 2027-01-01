using System.Data;
using System.Data.Common;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update;

/// <summary>Exposes provider ownership of commit and rollback to the offline bulk-delete tests.</summary>
internal sealed class BulkDeleteTransaction(BulkDeleteConnection connection, IsolationLevel isolation) : DbTransaction
{
    protected override DbConnection DbConnection => connection;
    public override IsolationLevel IsolationLevel => isolation;
    public override void Commit() => connection.Committed = true;
    public override void Rollback() => connection.RolledBack = true;
}
