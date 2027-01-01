using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Uses EF's relational concurrency model with binary version values.</summary>
public sealed class OpenEdgeConcurrencyFixture : F1RelationalFixture<byte[]>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public override TestHelpers TestHelpers => OpenEdgeTestHelpers.Instance;
}
