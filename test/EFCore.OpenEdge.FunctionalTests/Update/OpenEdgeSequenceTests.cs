using System;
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
            ISequence sequence = await CreateSequenceAsync(context, SequenceCustomerContext.SEQUENCE_NAME);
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
                await DropSequenceAsync(context, sequence);
            }
        }

        /// <summary>Ignoring both supplied and unset keys consumes one value per insert and updates related rows.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task IgnoredKeysAreGeneratedOnceAndPropagatedAsync(bool useAsync)
        {
            DbContextOptions<IgnoredSequenceCustomerContext> options = base.CreateOptionsBuilder<IgnoredSequenceCustomerContext>().Options;
            await using IgnoredSequenceCustomerContext context = new IgnoredSequenceCustomerContext(options);
            ISequence sequence = await CreateSequenceAsync(context, IgnoredSequenceCustomerContext.SEQUENCE_NAME);
            try
            {
                await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                Customer supplied = new Customer { Id = -100, Name = "Supplied key" };
                Customer unset = new Customer { Name = "Unset key" };
                Order order = new Order { Id = 6747, CustomerId = supplied.Id, OrderDate = new DateOnly(2025, 5, 1) };

                if (useAsync)
                {
                    await context.AddRangeAsync(supplied, order, unset);
                }
                else
                {
                    context.AddRange(supplied, order, unset);
                }

                Assert.Equal(-100, supplied.Id);
                PropertyEntry<Customer, int> key = context.Entry(unset).Property(customer => customer.Id);
                Assert.True(key.IsTemporary);

                int written = useAsync ? await context.SaveChangesAsync() : context.SaveChanges();

                Assert.Equal(3, written);
                Assert.False(key.IsTemporary);
                int[] generated = [supplied.Id, unset.Id];
                Array.Sort(generated);
                Assert.Equal(new[] { 6745, 6746 }, generated);
                Assert.Equal(supplied.Id, order.CustomerId);
                int storedKey = await context.Set<Order>().Where(row => row.Id == order.Id)
                    .Select(row => row.CustomerId).SingleAsync();
                Assert.Equal(supplied.Id, storedKey);
                await transaction.RollbackAsync();
            }
            finally
            {
                await DropSequenceAsync(context, sequence);
            }
        }

        /// <summary>An unset key with no generator must fail before inserting an unidentifiable row.</summary>
        [Fact]
        public void UnconfiguredKeyDoesNotInventASequence()
        {
            using ECommerceTestContext context = base.CreateContext();
            Customer customer = new Customer { Name = "Without a sequence" };
            context.Add(customer);
            NotSupportedException error = Assert.Throws<NotSupportedException>(() => context.SaveChanges());
            Assert.Contains("Supply the key", error.Message);
        }

        private static async Task<ISequence> CreateSequenceAsync(DbContext context, string name)
        {
            IModel model = context.GetService<IDesignTimeModel>().Model;
            ISequence sequence = model.FindSequence(name, "PUB");
            CreateSequenceOperation create = new CreateSequenceOperation
            {
                Name = sequence.Name,
                Schema = sequence.Schema,
                StartValue = sequence.StartValue,
                IncrementBy = sequence.IncrementBy
            };

            await ExecuteMigrationAsync(context, create);
            return sequence;
        }

        private static Task DropSequenceAsync(DbContext context, ISequence sequence)
        {
            DropSequenceOperation drop = new DropSequenceOperation { Name = sequence.Name, Schema = sequence.Schema };
            return ExecuteMigrationAsync(context, drop);
        }

        private static async Task ExecuteMigrationAsync(DbContext context, MigrationOperation operation)
        {
            IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
            IReadOnlyList<MigrationCommand> commands = generator.Generate([operation]);
            MigrationCommand command = Assert.Single(commands);
            await context.Database.ExecuteSqlRawAsync(command.CommandText);
        }
    }
}
