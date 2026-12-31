using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EFCore.OpenEdge.FunctionalTests.Update
{
    internal sealed class CustomerWriteContext(DbContextOptions<CustomerWriteContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            EntityTypeBuilder<Customer> customer = modelBuilder.Entity<Customer>();
            customer.Ignore(entity => entity.Orders);
            customer.Property(entity => entity.Email).IsConcurrencyToken();
            customer.Property<string>("RowIdentifier").HasColumnName("rowid").ValueGeneratedOnAddOrUpdate();
        }
    }
}
