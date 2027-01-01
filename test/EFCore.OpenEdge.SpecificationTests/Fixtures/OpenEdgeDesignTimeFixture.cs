using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the DesignTime model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeDesignTimeFixture : Microsoft.EntityFrameworkCore.DesignTimeTestBase<OpenEdgeDesignTimeFixture>.DesignTimeFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
