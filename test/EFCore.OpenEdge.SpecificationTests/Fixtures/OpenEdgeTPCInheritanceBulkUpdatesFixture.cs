using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPCInheritanceBulkUpdatesFixture model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPCInheritanceBulkUpdatesFixture : Microsoft.EntityFrameworkCore.BulkUpdates.Inheritance.TPCInheritanceBulkUpdatesFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
