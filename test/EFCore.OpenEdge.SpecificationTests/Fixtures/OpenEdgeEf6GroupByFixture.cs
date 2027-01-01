using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the Ef6GroupBy model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeEf6GroupByFixture : Microsoft.EntityFrameworkCore.Query.Ef6GroupByTestBase<OpenEdgeEf6GroupByFixture>.Ef6GroupByFixtureBase, ITestSqlLoggerFactory
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public TestSqlLoggerFactory TestSqlLoggerFactory => (TestSqlLoggerFactory)base.ListLoggerFactory;
}
