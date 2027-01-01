using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Supplies the physical Northwind inventory columns used by the FromSql and SqlQuery tests.</summary>
public sealed class OpenEdgeNorthwindRawSqlQueryFixture : NorthwindQueryRelationalFixture<NoopModelCustomizer>
{
    /// <inheritdoc />
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override string StoreName => nameof(OpenEdgeNorthwindRawSqlQueryFixture);

    /// <inheritdoc />
    protected override async Task SeedAsync(NorthwindContext context)
    {
        // NorthwindContext ignores these properties, but the raw stock predicate reads both
        // from the database. The dedicated store recreates Products before every fresh seed.
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE \"Products\" ADD \"UnitsOnOrder\" INTEGER");
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE \"Products\" ADD \"ReorderLevel\" INTEGER");
        await base.SeedAsync(context);

        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync();
        foreach (Product product in NorthwindData.Instance.Products)
        {
            int? unitsOnOrder = product.UnitsOnOrder;
            int? reorderLevel = product.ReorderLevel;
            await context.Database.ExecuteSqlAsync($"""
                UPDATE "Products" SET "UnitsOnOrder" = {unitsOnOrder}, "ReorderLevel" = {reorderLevel}
                WHERE "ProductID" = {product.ProductID}
                """);
        }

        await transaction.CommitAsync();
    }
}
