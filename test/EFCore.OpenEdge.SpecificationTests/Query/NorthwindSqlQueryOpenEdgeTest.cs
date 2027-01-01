namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindSqlQuery specifications on OpenEdge.</summary>
public sealed class NorthwindSqlQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindSqlQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture)
{
    protected override System.Data.Common.DbParameter CreateDbParameter(string name, object value)
        => new System.Data.Odbc.OdbcParameter(name, value);
}
