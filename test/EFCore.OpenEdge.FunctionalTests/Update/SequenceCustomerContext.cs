using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EFCore.OpenEdge.FunctionalTests.Update
{
    internal sealed class SequenceCustomerContext(DbContextOptions<SequenceCustomerContext> options) : DbContext(options)
    {
        internal const string SEQUENCE_NAME = "CUSTOMER_KEY_TEST_PROVIDER";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.HasSequence<int>(SEQUENCE_NAME, "PUB").StartsAt(6733).IncrementsBy(2);
            EntityTypeBuilder<Customer> customers = modelBuilder.Entity<Customer>();
            customers.Ignore(customer => customer.Orders);
            customers.Property(customer => customer.Id).UseOpenEdgeSequence(SEQUENCE_NAME);
        }
    }
}
