namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core FromSqlQuery specifications on OpenEdge.</summary>
public sealed class FromSqlQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.FromSqlQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture)
{
    protected override System.Data.Common.DbParameter CreateDbParameter(string name, object value)
        => new System.Data.Odbc.OdbcParameter(name, value);
}
