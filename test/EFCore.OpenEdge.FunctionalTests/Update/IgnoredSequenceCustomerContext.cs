using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EFCore.OpenEdge.FunctionalTests.Update;

internal sealed class IgnoredSequenceCustomerContext(DbContextOptions<IgnoredSequenceCustomerContext> options) : DbContext(options)
{
    internal const string SEQUENCE_NAME = "IGNORED_KEY_TEST_PROVIDER";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasSequence<int>(SEQUENCE_NAME, "PUB").StartsAt(6745);
        PropertyBuilder<int> key = modelBuilder.Entity<Customer>().Property(customer => customer.Id);
        key.UseOpenEdgeSequence(SEQUENCE_NAME, "PUB");
        key.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
        modelBuilder.Entity<Order>().Ignore(order => order.OrderItems);
    }
}
