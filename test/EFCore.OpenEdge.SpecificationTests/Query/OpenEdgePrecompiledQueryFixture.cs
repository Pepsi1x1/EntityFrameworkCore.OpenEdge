using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Supplies database and compiler references for the PrecompiledQuery tests.</summary>
public sealed class OpenEdgePrecompiledQueryFixture : PrecompiledQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        OpenEdgeClientCascades.Configure(modelBuilder);
    }

    /// <inheritdoc />
    public override PrecompiledQueryTestHelpers PrecompiledQueryTestHelpers => OpenEdgePrecompiledQueryHelpers.Instance;
}
