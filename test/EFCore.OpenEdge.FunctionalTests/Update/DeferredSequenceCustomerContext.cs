using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.FunctionalTests.Update;

internal sealed class DeferredSequenceCustomerContext(DbContextOptions<DeferredSequenceCustomerContext> options) : DbContext(options)
{
    internal const string SEQUENCE_NAME = "DEFERRED_KEY_TEST_PROVIDER";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasSequence<int>(SEQUENCE_NAME, "PUB").StartsAt(6760);
        modelBuilder.Entity<Customer>().Property(customer => customer.Id).UseOpenEdgeSequenceOnSave(SEQUENCE_NAME, "PUB");
        modelBuilder.Entity<Order>().Ignore(order => order.OrderItems);
    }
}
