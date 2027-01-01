using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Update;

/// <summary>Runs the EF Core JsonUpdate specifications on OpenEdge.</summary>
public sealed class JsonUpdateOpenEdgeTest(OpenEdgeJsonUpdateFixture fixture)
    : Microsoft.EntityFrameworkCore.Update.JsonUpdateTestBase<OpenEdgeJsonUpdateFixture>(fixture)
{
    protected override void ClearLog() => ((TestSqlLoggerFactory)base.Fixture.ListLoggerFactory).Clear();
}
