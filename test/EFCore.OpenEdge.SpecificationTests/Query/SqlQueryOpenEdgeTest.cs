namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core SqlQuery specifications on OpenEdge.</summary>
public sealed class SqlQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.SqlQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture)
{
    protected override System.Data.Common.DbParameter CreateDbParameter(string name, object value)
        => new System.Data.Odbc.OdbcParameter(name, value);
}
