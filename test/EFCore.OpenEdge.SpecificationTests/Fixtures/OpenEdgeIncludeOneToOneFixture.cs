using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the IncludeOneToOne model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeIncludeOneToOneFixture : Microsoft.EntityFrameworkCore.Query.IncludeOneToOneTestBase<OpenEdgeIncludeOneToOneFixture>.OneToOneQueryFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
