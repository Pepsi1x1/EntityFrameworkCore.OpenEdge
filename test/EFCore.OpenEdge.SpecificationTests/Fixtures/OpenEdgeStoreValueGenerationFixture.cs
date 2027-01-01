using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the StoreValueGeneration model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeStoreValueGenerationFixture : Microsoft.EntityFrameworkCore.Update.StoreValueGenerationFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
