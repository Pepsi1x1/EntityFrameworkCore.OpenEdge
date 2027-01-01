using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EFCore.OpenEdge.FunctionalTests.Update;

internal sealed class ReadOnlySequenceCustomerContext(DbContextOptions<ReadOnlySequenceCustomerContext> options) : DbContext(options)
{
    internal const string SEQUENCE_NAME = "READ_ONLY_KEY_TEST_PROVIDER";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasSequence<int>(SEQUENCE_NAME, "PUB").StartsAt(6755);
        EntityTypeBuilder<Customer> customers = modelBuilder.Entity<Customer>();
        customers.Ignore(customer => customer.Orders);
        PropertyBuilder<int> key = customers.Property(customer => customer.Id);
        key.UseOpenEdgeSequence(SEQUENCE_NAME, "PUB");
        key.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Throw);
    }
}
