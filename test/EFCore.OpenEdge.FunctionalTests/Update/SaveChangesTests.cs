using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Update
{
    /// <summary>
    /// Verifies ODBC parameter positions, generated values and conflict handling against OpenEdge.
    /// </summary>
    public sealed class SaveChangesTests : ECommerceTestBase
    {
        /// <summary>
        /// A nullable concurrency token participates in both the SET and WHERE clauses.
        /// </summary>
        [Fact]
        public async Task GeneratedRowIdAndOriginalValuesSurviveSuccessiveWritesAsync()
        {
            SqlCapturingInterceptor capture = new SqlCapturingInterceptor();
            DbContextOptions<CustomerWriteContext> options = base.CreateOptionsBuilder<CustomerWriteContext>()
                .AddInterceptors(capture)
                .Options;
            await using CustomerWriteContext context = new CustomerWriteContext(options);
            context.Database.AutoSavepointsEnabled = false;
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

            Customer customer = new Customer { Id = 6731, Name = "O'Neil ?", Age = 19, IsActive = true };
            EntityEntry<Customer> entry = context.Add(customer);
            int inserted = context.SaveChanges();

            Assert.Equal(1, inserted);
            string rowId = entry.Property<string>("RowIdentifier").CurrentValue;
            Assert.False(string.IsNullOrEmpty(rowId));
            Assert.DoesNotContain(customer.Name, capture.CapturedSql[0]);
            Assert.Contains(capture.CapturedParameters[0], parameter => Equals(parameter.Value, customer.Name));

            capture.Clear();
            customer.Email = "updated@example.com";
            customer.Name = "First update";
            int updated = await context.SaveChangesAsync();
            Assert.Equal(1, updated);
            Assert.Contains("\"Email\" IS NULL", capture.CapturedSql[0]);
            DbParameter[] firstParameters = capture.CapturedParameters[0];
            Assert.Equal(new object[] { customer.Email, customer.Name, customer.Id }, firstParameters.Select(parameter => parameter.Value));

            capture.Clear();
            string previousEmail = customer.Email;
            customer.Email = "new@example.com";
            customer.Name = "Second update";
            updated = context.SaveChanges();
            Assert.Equal(1, updated);
            DbParameter[] secondParameters = capture.CapturedParameters[0];
            Assert.Equal(new object[] { customer.Email, customer.Name, customer.Id, previousEmail }, secondParameters.Select(parameter => parameter.Value));
            Assert.Equal(rowId, entry.Property<string>("RowIdentifier").CurrentValue);

            entry.Property(entity => entity.Email).OriginalValue = previousEmail;
            customer.Name = "Stale update";
            DbUpdateConcurrencyException conflict = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => context.SaveChangesAsync());
            EntityEntry failed = Assert.Single(conflict.Entries);
            Assert.Same(customer, failed.Entity);
            await transaction.RollbackAsync();
        }

        /// <summary>A missing row during an asynchronous delete reports the tracked entity.</summary>
        [Fact]
        public async Task DeletingMissingCustomerThrowsConcurrencyExceptionAsync()
        {
            await using ECommerceTestContext context = base.CreateContext();
            Customer missing = new Customer { Id = 6732 };
            context.Remove(missing);

            DbUpdateConcurrencyException conflict = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => context.SaveChangesAsync());
            EntityEntry failed = Assert.Single(conflict.Entries);
            Assert.Same(missing, failed.Entity);
        }
    }
}
