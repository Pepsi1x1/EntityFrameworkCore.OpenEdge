using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the OverzealousInitialization model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeOverzealousInitializationFixture : Microsoft.EntityFrameworkCore.OverzealousInitializationTestBase<OpenEdgeOverzealousInitializationFixture>.OverzealousInitializationFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
