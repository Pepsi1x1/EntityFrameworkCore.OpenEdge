using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the StoreGeneratedFixup model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeStoreGeneratedFixupFixture : Microsoft.EntityFrameworkCore.StoreGeneratedFixupRelationalTestBase<OpenEdgeStoreGeneratedFixupFixture>.StoreGeneratedFixupRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
