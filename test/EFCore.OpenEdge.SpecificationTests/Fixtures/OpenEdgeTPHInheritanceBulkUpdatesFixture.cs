using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPHInheritanceBulkUpdatesFixture model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPHInheritanceBulkUpdatesFixture : Microsoft.EntityFrameworkCore.BulkUpdates.Inheritance.TPHInheritanceBulkUpdatesFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
