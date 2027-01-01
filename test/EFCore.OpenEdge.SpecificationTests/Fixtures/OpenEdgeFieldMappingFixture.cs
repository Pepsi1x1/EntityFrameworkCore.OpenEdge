using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the FieldMapping model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeFieldMappingFixture : Microsoft.EntityFrameworkCore.FieldMappingTestBase<OpenEdgeFieldMappingFixture>.FieldMappingFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
