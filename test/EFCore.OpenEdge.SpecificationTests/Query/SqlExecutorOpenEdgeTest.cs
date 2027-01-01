using System.Data.Common;
using System.Data.Odbc;
using Microsoft.EntityFrameworkCore.Query;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Executes the Northwind commands through the OpenEdge ODBC driver.</summary>
public sealed class SqlExecutorOpenEdgeTest(OpenEdgeSqlExecutorFixture fixture)
    : SqlExecutorTestBase<OpenEdgeSqlExecutorFixture>(fixture)
{
    protected override DbParameter CreateDbParameter(string name, object value) => new OdbcParameter(name, value);

    protected override string TenMostExpensiveProductsSproc => "CALL \"TenMostExpensiveProducts\"()";

    protected override string CustomerOrderHistorySproc => "CALL \"CustOrderHist\"(?)";

    protected override string CustomerOrderHistoryWithGeneratedParameterSproc => "CALL \"CustOrderHist\"({0})";
}
