using System;
using System.Data.Odbc;

namespace EFCore.OpenEdge.FunctionalTests.Update;

/// <summary>Retires the extra sessions opened by the concurrent database tests.</summary>
public sealed class ConcurrentConnectionPool : IDisposable
{
    /// <inheritdoc />
    public void Dispose()
    {
        // Idle sessions can hold previous schema state and make a later DDL
        // commit fail without an ODBC diagnostic. All test contexts are now closed.
        OdbcConnection.ReleaseObjectPool();
    }
}
