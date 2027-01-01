using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the F1 model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeF1Fixture : Microsoft.EntityFrameworkCore.F1FixtureBase<byte[]>
{
    public override RelationalTestHelpers TestHelpers => OpenEdgeTestHelpers.Instance;

    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
