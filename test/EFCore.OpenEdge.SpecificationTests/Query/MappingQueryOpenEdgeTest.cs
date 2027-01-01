using System.Linq;
using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Exercises relational mapping and query materialization.</summary>
public sealed class MappingQueryOpenEdgeTest(OpenEdgeMappingFixture fixture)
    : MappingQueryTestBase<OpenEdgeMappingFixture>(fixture)
{
    // EF declares its mapped types as protected members of the test class.
    // Replace the deliberately broken customer mapping and supply the same
    // Northwind rows that providers with a preloaded database read.
    internal static void ConfigureMapping(ModelBuilder modelBuilder, string schema)
    {
        NorthwindData data = NorthwindData.Instance;
        EntityTypeBuilder<MappedCustomer> customers = modelBuilder.Entity<MappedCustomer>();
        customers.ToTable("Customers", schema);
        customers.Property(customer => customer.CompanyName2).HasColumnName("CompanyName");
        customers.HasData(data.Customers.Select(customer => new { customer.CustomerID, CompanyName2 = customer.CompanyName }));

        EntityTypeBuilder<MappedEmployee> employees = modelBuilder.Entity<MappedEmployee>();
        employees.Property(employee => employee.EmployeeID).ValueGeneratedNever();
        employees.HasData(data.Employees.Select(employee => new { employee.EmployeeID, City2 = employee.City }));

        EntityTypeBuilder<MappedOrder> orders = modelBuilder.Entity<MappedOrder>();
        orders.Property(order => order.OrderID).ValueGeneratedNever();
        orders.HasData(data.Orders.Select(order => new { order.OrderID, ShipVia2 = (ShipVia?)order.ShipVia }));
    }
}
