using System;
using System.Threading;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using EFCore.OpenEdge.FunctionalTests.Update;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update;

/// <summary>Checks sequence-backed graph tracking before a database connection is available.</summary>
public sealed class OpenEdgeDeferredSequenceTests
{
    /// <summary>The principal and its dependent share a temporary value without changing their CLR keys.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TrackingAnUnsavedGraphDoesNotOpenAConnectionAsync(bool useAsync)
    {
        await using DeferredSequenceCustomerContext context = CreateContext();
        Customer customer = new Customer { Name = "Pending" };
        Order order = new Order { Id = 1, Customer = customer };
        EntityEntry<Order> entry = useAsync ? await context.AddAsync(order) : context.Add(order);

        PropertyEntry<Customer, int> key = context.Entry(customer).Property(row => row.Id);
        PropertyEntry<Order, int> foreignKey = entry.Property(row => row.CustomerId);
        Assert.True(key.IsTemporary);
        Assert.True(foreignKey.IsTemporary);
        Assert.NotEqual(0, key.CurrentValue);
        Assert.Equal(key.CurrentValue, foreignKey.CurrentValue);
        Assert.Equal(0, customer.Id);
        Assert.Equal(0, order.CustomerId);
    }

    /// <summary>The on-save option preserves explicit keys under the default before-save behavior.</summary>
    [Fact]
    public void ExplicitKeysRemainPermanent()
    {
        using DeferredSequenceCustomerContext context = CreateContext();
        Customer customer = new Customer { Id = 42, Name = "Supplied" };
        EntityEntry<Customer> entry = context.Add(customer);

        PropertyEntry<Customer, int> key = entry.Property(row => row.Id);
        Assert.False(key.IsTemporary);
        Assert.Equal(42, key.CurrentValue);
    }

    /// <summary>A pre-canceled save leaves the entity available for a later attempt.</summary>
    [Fact]
    public async Task CancellationLeavesTemporaryKeyIntactAsync()
    {
        await using DeferredSequenceCustomerContext context = CreateContext();
        Customer customer = new Customer { Name = "Pending" };
        EntityEntry<Customer> entry = context.Add(customer);
        PropertyEntry<Customer, int> key = entry.Property(row => row.Id);
        int trackingValue = key.CurrentValue;
        CancellationToken cancelled = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.SaveChangesAsync(cancelled));

        Assert.Equal(EntityState.Added, entry.State);
        Assert.True(key.IsTemporary);
        Assert.Equal(trackingValue, key.CurrentValue);
        Assert.Equal(0, customer.Id);
    }

    private static DeferredSequenceCustomerContext CreateContext()
    {
        DbContextOptions<DeferredSequenceCustomerContext> options = new DbContextOptionsBuilder<DeferredSequenceCustomerContext>()
            .UseOpenEdge("DSN=Offline", "PUB")
            .Options;
        return new DeferredSequenceCustomerContext(options);
    }
}
