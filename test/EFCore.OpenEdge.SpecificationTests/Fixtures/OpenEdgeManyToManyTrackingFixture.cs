using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the ManyToManyTracking model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeManyToManyTrackingFixture : Microsoft.EntityFrameworkCore.ManyToManyTrackingRelationalTestBase<OpenEdgeManyToManyTrackingFixture>.ManyToManyTrackingRelationalFixture, ITestSqlLoggerFactory
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public TestSqlLoggerFactory TestSqlLoggerFactory => (TestSqlLoggerFactory)base.ListLoggerFactory;
}
