using Microsoft.EntityFrameworkCore.Query;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Checks Northwind procedure calls and composition through FromSql.</summary>
public sealed class FromSqlSprocQueryOpenEdgeTest(OpenEdgeFromSqlSprocFixture fixture)
    : FromSqlSprocQueryTestBase<OpenEdgeFromSqlSprocFixture>(fixture)
{
    protected override string TenMostExpensiveProductsSproc => "CALL \"TenMostExpensiveProducts\"()";

    protected override string CustomerOrderHistorySproc => "CALL \"CustOrderHist\"({0})";
}
