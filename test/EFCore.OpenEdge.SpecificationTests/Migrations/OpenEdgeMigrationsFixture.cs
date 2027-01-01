using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Creates the provider-specific migration test store.</summary>
public sealed class OpenEdgeMigrationsFixture : MigrationsTestBase<OpenEdgeMigrationsFixture>.MigrationsFixtureBase
{
    /// <inheritdoc />
    public override RelationalTestHelpers TestHelpers => OpenEdgeTestHelpers.Instance;

    protected override string StoreName => nameof(OpenEdgeMigrationsFixture);
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
