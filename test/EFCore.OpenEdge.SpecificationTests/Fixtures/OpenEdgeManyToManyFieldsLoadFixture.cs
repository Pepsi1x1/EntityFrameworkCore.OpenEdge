using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the ManyToManyFieldsLoad model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeManyToManyFieldsLoadFixture : Microsoft.EntityFrameworkCore.ManyToManyFieldsLoadTestBase<OpenEdgeManyToManyFieldsLoadFixture>.ManyToManyFieldsLoadFixtureBase, ITestSqlLoggerFactory
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public TestSqlLoggerFactory TestSqlLoggerFactory => (TestSqlLoggerFactory)base.ListLoggerFactory;
}
