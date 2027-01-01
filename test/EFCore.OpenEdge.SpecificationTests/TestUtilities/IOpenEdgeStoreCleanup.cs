using System.Data.Odbc;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities;

/// <summary>Resets fixture-owned objects outside the generated schema before its tables are dropped.</summary>
internal interface IOpenEdgeStoreCleanup
{
    void Reset(OdbcConnection connection, string owner);
}
