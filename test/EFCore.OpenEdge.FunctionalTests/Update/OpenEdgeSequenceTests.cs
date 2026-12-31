using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Update
{
    /// <summary>Checks opt-in sequence generation using real OpenEdge SQL and ODBC.</summary>
    public sealed class OpenEdgeSequenceTests : ECommerceTestBase
    {
        /// <summary>Sequence values are permanent at Add time and explicit values consume no sequence numbers.</summary>
        [Fact]
        public async Task AddAndAddAsyncObtainPermanentKeysAsync()
        {
            DbContextOptions<SequenceCustomerContext> options = base.CreateOptionsBuilder<SequenceCustomerContext>().Options;
            await using SequenceCustomerContext context = new SequenceCustomerContext(options);
            IModel model = context.GetService<IDesignTimeModel>().Model;
            ISequence sequence = model.FindSequence(SequenceCustomerContext.SEQUENCE_NAME, "PUB");
            CreateSequenceOperation create = new CreateSequenceOperation
            {
                Name = sequence.Name,
                Schema = sequence.Schema,
                StartValue = sequence.StartValue,
                IncrementBy = sequence.IncrementBy
            };

            await ExecuteMigrationAsync(context, create);
            try
            {
                await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                Customer first = new Customer { Name = "First" };
                Customer supplied = new Customer { Id = 6734, Name = "Explicit" };
                Customer second = new Customer { Name = "Second" };

                EntityEntry<Customer> firstEntry = context.Add(first);
                context.Add(supplied);
                EntityEntry<Customer> secondEntry = await context.AddAsync(second);

                Assert.False(firstEntry.Property(customer => customer.Id).IsTemporary);
                Assert.False(secondEntry.Property(customer => customer.Id).IsTemporary);
                Assert.Equal(6733, first.Id);
                Assert.Equal(6734, supplied.Id);
                Assert.Equal(6735, second.Id);
                int written = await context.SaveChangesAsync();
                Assert.Equal(3, written);
                int[] keys = await context.Set<Customer>()
                    .Where(customer => customer.Id >= 6733 && customer.Id <= 6735)
                    .OrderBy(customer => customer.Id)
                    .Select(customer => customer.Id)
                    .ToArrayAsync();
                Assert.Equal(new[] { 6733, 6734, 6735 }, keys);
                await transaction.RollbackAsync();
            }
            finally
            {
                DropSequenceOperation drop = new DropSequenceOperation { Name = sequence.Name, Schema = sequence.Schema };
                await ExecuteMigrationAsync(context, drop);
            }
        }

        /// <summary>An unset key with no generator must fail before inserting an unidentifiable row.</summary>
        [Fact]
        public void UnconfiguredKeyDoesNotInventASequence()
        {
            using ECommerceTestContext context = base.CreateContext();
            Customer customer = new Customer { Name = "Without a sequence" };
            context.Add(customer);
            System.NotSupportedException error = Assert.Throws<System.NotSupportedException>(() => context.SaveChanges());
            Assert.Contains("Supply the key", error.Message);
        }

        private static async Task ExecuteMigrationAsync(SequenceCustomerContext context, MigrationOperation operation)
        {
            IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
            IReadOnlyList<MigrationCommand> commands = generator.Generate([operation]);
            MigrationCommand command = Assert.Single(commands);
            await context.Database.ExecuteSqlRawAsync(command.CommandText);
        }
    }
}
