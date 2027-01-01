using System.Collections.Generic;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Exercises explicit and ambient transactions through the ODBC provider.</summary>
public sealed class TransactionOpenEdgeTest(OpenEdgeTransactionFixture fixture)
    : TransactionTestBase<OpenEdgeTransactionFixture>(fixture)
{
    protected override bool SnapshotSupported => false;

    protected override bool SavepointsSupported => false;

    // The model types are protected members of TransactionTestBase. Keep the queries here so
    // EF uses the fixture's mapped schema and keys when resetting the shared transaction data.
    internal static async Task RemoveRowsAsync(DbContext context)
    {
        DbSet<TransactionOrder> orders = context.Set<TransactionOrder>();
        DbSet<TransactionCustomer> customers = context.Set<TransactionCustomer>();
        List<TransactionOrder> existingOrders = await orders.ToListAsync();
        List<TransactionCustomer> existingCustomers = await customers.ToListAsync();
        orders.RemoveRange(existingOrders);
        customers.RemoveRange(existingCustomers);
        await context.SaveChangesAsync();
    }

    protected override DbContext CreateContextWithConnectionString()
    {
        DbContextOptionsBuilder options = new DbContextOptionsBuilder();
        // Keep the store's owner and connection interceptor when replacing the shared connection.
        base.TestStore.AddProviderOptions(options);
        options.UseOpenEdge(base.TestStore.ConnectionString);
        base.Fixture.AddOptions(options);
        options.UseInternalServiceProvider(base.Fixture.ServiceProvider);
        return new DbContext(options.Options);
    }
}
