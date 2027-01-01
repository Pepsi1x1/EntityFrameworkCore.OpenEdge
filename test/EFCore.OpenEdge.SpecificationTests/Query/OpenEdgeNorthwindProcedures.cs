using System;
using System.Data.Common;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Installs the Northwind procedures on the same SQL owner as the seeded tables.</summary>
public abstract class OpenEdgeNorthwindProcedures<TModelCustomizer> : NorthwindQueryRelationalFixture<TModelCustomizer>
    where TModelCustomizer : ITestModelCustomizer, new()
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override string StoreName => this.GetType().Name;

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        modelBuilder.Entity<MostExpensiveProduct>().HasNoKey().ToView(null);
        modelBuilder.Entity<CustomerOrderHistory>().HasNoKey().ToView(null);
    }

    protected override async Task SeedAsync(NorthwindContext context)
    {
        await base.SeedAsync(context);
        string? owner = context.Model.GetDefaultSchema();
        if (owner == null || !owner.StartsWith("EFSPEC_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Northwind procedures require a dedicated test schema.");
        }

        await context.Database.OpenConnectionAsync();
        try
        {
            await using DbCommand command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = $$"""
                CREATE PROCEDURE "{{owner}}"."TenMostExpensiveProducts" ()
                RESULT (TenMostExpensiveProducts VARCHAR(255), UnitPrice DECIMAL(18,2))
                BEGIN
                SQLCursor rows = new SQLCursor("SELECT ProductName, UnitPrice FROM {{owner}}.Products ORDER BY UnitPrice DESC, ProductID FETCH FIRST 10 ROWS ONLY");
                rows.open();
                rows.fetch();
                while (rows.found()) {
                    SQLResultSet.set(1, (String) rows.getValue(1, VARCHAR));
                    SQLResultSet.set(2, (java.math.BigDecimal) rows.getValue(2, DECIMAL));
                    SQLResultSet.insert();
                    rows.fetch();
                }
                rows.close();
                END
                """;
            await command.ExecuteNonQueryAsync();

            command.CommandText = $$"""
                CREATE PROCEDURE "{{owner}}"."CustOrderHist" (IN CustomerCode VARCHAR(5))
                RESULT (ProductName VARCHAR(255), Total INTEGER)
                BEGIN
                SQLCursor rows = new SQLCursor("SELECT p.ProductName, CAST(SUM(d.Quantity) AS INTEGER) "
                    + "FROM {{owner}}.Orders o JOIN {{owner}}.OrderDetails d ON o.OrderID = d.OrderID "
                    + "JOIN {{owner}}.Products p ON p.ProductID = d.ProductID "
                    + "WHERE o.CustomerID = ? GROUP BY p.ProductName ORDER BY p.ProductName");
                rows.setParam(1, CustomerCode);
                rows.open();
                rows.fetch();
                while (rows.found()) {
                    SQLResultSet.set(1, (String) rows.getValue(1, VARCHAR));
                    SQLResultSet.set(2, (Integer) rows.getValue(2, INTEGER));
                    SQLResultSet.insert();
                    rows.fetch();
                }
                rows.close();
                END
                """;
            await command.ExecuteNonQueryAsync();
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }
}
