using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestModels.UpdatesModel;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Update;

namespace EFCore.OpenEdge.SpecificationTests.Update;

/// <summary>Provides the relational update model on OpenEdge.</summary>
public sealed class OpenEdgeUpdatesFixture : UpdatesRelationalTestBase<OpenEdgeUpdatesFixture>.UpdatesRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        // Both product navigations share ProductCategory.ProductId and must reference the same table.
        modelBuilder.Entity<ProductBase>().Property(product => product.Id).ValueGeneratedOnAdd();
    }
}
