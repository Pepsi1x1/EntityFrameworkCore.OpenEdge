using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the ComplexCollectionJsonUpdate model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeComplexCollectionJsonUpdateFixture : Microsoft.EntityFrameworkCore.Update.ComplexCollectionJsonUpdateTestBase<OpenEdgeComplexCollectionJsonUpdateFixture>.ComplexCollectionJsonUpdateFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
