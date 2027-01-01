using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Supplies the full Northwind rows used by the FromSql and SqlQuery tests.</summary>
public sealed class OpenEdgeNorthwindRawSqlQueryFixture : NorthwindQueryRelationalFixture<NoopModelCustomizer>
{
    /// <inheritdoc />
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override string StoreName => nameof(OpenEdgeNorthwindRawSqlQueryFixture);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);

        // The SQL tests also materialize unmapped DTOs from SELECT *. The default
        // Northwind model ignores these fields even though the source rows contain them.
        EntityTypeBuilder<Order> order = modelBuilder.Entity<Order>();
        // The physical Northwind employee key is a signed INTEGER. EF's mapped
        // entities use uint, whereas the unmapped DTOs read the store type directly.
        order.Property(o => o.EmployeeID).HasConversion<int>();
        order.Property(o => o.Freight);
        order.Property(o => o.RequiredDate);
        order.Property(o => o.ShipAddress);
        order.Property(o => o.ShipCity);
        order.Property(o => o.ShipCountry);
        order.Property(o => o.ShipName);
        order.Property(o => o.ShipPostalCode);
        order.Property(o => o.ShipRegion);
        order.Property(o => o.ShipVia);
        order.Property(o => o.ShippedDate);

        EntityTypeBuilder<Employee> employee = modelBuilder.Entity<Employee>();
        employee.Property(e => e.EmployeeID).HasConversion<int>();
        employee.Property(e => e.ReportsTo).HasConversion<int>();
        employee.Property(e => e.Address);
        employee.Property(e => e.BirthDate);
        employee.Property(e => e.Extension);
        employee.Property(e => e.HireDate);
        employee.Property(e => e.HomePhone);
        employee.Property(e => e.LastName);
        employee.Property(e => e.Notes);
        employee.Property(e => e.Photo);
        employee.Property(e => e.PhotoPath);
        employee.Property(e => e.PostalCode);
        employee.Property(e => e.Region);
        employee.Property(e => e.TitleOfCourtesy);
    }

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
