using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the PropertyValues model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgePropertyValuesFixture : Microsoft.EntityFrameworkCore.PropertyValuesRelationalTestBase<OpenEdgePropertyValuesFixture>.PropertyValuesRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
