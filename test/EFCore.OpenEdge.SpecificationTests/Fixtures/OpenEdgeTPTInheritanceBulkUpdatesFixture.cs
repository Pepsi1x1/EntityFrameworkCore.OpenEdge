using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPTInheritanceBulkUpdatesFixture model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPTInheritanceBulkUpdatesFixture : Microsoft.EntityFrameworkCore.BulkUpdates.Inheritance.TPTInheritanceBulkUpdatesFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
