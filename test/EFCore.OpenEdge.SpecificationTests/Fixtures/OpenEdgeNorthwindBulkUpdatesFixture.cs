using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the NorthwindBulkUpdates model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeNorthwindBulkUpdatesFixture : Microsoft.EntityFrameworkCore.BulkUpdates.NorthwindBulkUpdatesRelationalFixture<NoopModelCustomizer>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
