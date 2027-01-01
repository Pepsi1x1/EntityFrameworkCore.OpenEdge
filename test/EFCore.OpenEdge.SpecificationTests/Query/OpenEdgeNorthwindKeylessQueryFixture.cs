// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../EFCore-LICENSE.txt.
// Mappings and category names adapted from dotnet/efcore v11.0.1, NorthwindRelationalContext and NorthwindData.

using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Maps keyless Northwind queries to the seeded tables and product catalog view.</summary>
public sealed class OpenEdgeNorthwindKeylessQueryFixture : NorthwindQueryRelationalFixture<NoopModelCustomizer>
{
    /// <inheritdoc />
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override string StoreName => nameof(OpenEdgeNorthwindKeylessQueryFixture);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);

        modelBuilder.Entity<CustomerQuery>().ToSqlQuery("""
            SELECT "CompanyName", "ContactName", "ContactTitle", "Address", "City"
            FROM "Customers"
            """);
        // Read the existing Orders table as a keyless source. OpenEdge drops
        // matching rows from a derived SELECT * when a correlated EXISTS also
        // reads Orders through a customer navigation.
        modelBuilder.Entity<OrderQuery>().ToView("Orders");
        modelBuilder.Entity<CustomerQueryWithQueryFilter>().ToSqlQuery("""
            SELECT c."CompanyName", COUNT(o."OrderID") AS "OrderCount", 'A' AS "SearchTerm"
            FROM "Customers" c LEFT JOIN "Orders" o ON c."CustomerID" = o."CustomerID"
            GROUP BY c."CustomerID", c."CompanyName"
            """);
        modelBuilder.Entity<ProductQuery>().ToSqlQuery("""
            SELECT "ProductID", "ProductName", 'Food' AS "CategoryName"
            FROM "Products" WHERE "Discontinued" = 0
            """);

        // The default model ignores CategoryID. Restore the actual foreign-key values
        // on the seeded products so the catalog view can join the Northwind categories.
        modelBuilder.Entity<Product>().Property(product => product.CategoryID);
        modelBuilder.Entity<Category>(category =>
        {
            category.ToTable("Categories");
            category.HasKey(row => row.CategoryID);
            category.Property(row => row.CategoryID).ValueGeneratedNever();
            category.Property(row => row.CategoryName).HasMaxLength(15);
            category.HasData(
                new Category(1, "Beverages"),
                new Category(2, "Condiments"),
                new Category(3, "Confections"),
                new Category(4, "Dairy Products"),
                new Category(5, "Grains/Cereals"),
                new Category(6, "Meat/Poultry"),
                new Category(7, "Produce"),
                new Category(8, "Seafood"));
        });
        modelBuilder.Entity<ProductView>().ToView("Alphabetical list of products");
    }

    /// <inheritdoc />
    protected override async Task SeedAsync(NorthwindContext context)
    {
        await base.SeedAsync(context);
        await context.Database.ExecuteSqlRawAsync("""
            CREATE VIEW "Alphabetical list of products" AS
            SELECT p."ProductID", p."ProductName", c."CategoryName"
            FROM "Products" p INNER JOIN "Categories" c ON p."CategoryID" = c."CategoryID"
            WHERE p."Discontinued" = 0
            """);
    }

    private sealed record Category(int CategoryID, string CategoryName);
}
