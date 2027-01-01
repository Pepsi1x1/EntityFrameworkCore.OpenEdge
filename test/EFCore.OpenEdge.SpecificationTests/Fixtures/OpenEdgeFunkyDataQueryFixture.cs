using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the FunkyDataQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeFunkyDataQueryFixture : Microsoft.EntityFrameworkCore.Query.FunkyDataQueryTestBase<OpenEdgeFunkyDataQueryFixture>.FunkyDataQueryFixtureBase, ITestSqlLoggerFactory
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public TestSqlLoggerFactory TestSqlLoggerFactory => (TestSqlLoggerFactory)base.ListLoggerFactory;
}
