using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the FieldsOnlyLoad model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeFieldsOnlyLoadFixture : Microsoft.EntityFrameworkCore.FieldsOnlyLoadTestBase<OpenEdgeFieldsOnlyLoadFixture>.FieldsOnlyLoadFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
