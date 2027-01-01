using System;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query
{
    /// <summary>Checks string translations across consecutive nonempty, empty and null values.</summary>
    [Collection("OpenEdge database")]
    public sealed class OpenEdgeStringBoundaryTests : OpenEdgeTestBase
    {
        /// <summary>Empty patterns match every non-null string, including an empty string.</summary>
        [Fact]
        public void EmptySearchMatchesOnlyNonNullInputs()
            => this.WithCustomers(customers =>
            {
                int[] matches = customers.Where(customer => customer.Email.Contains(""))
                    .OrderBy(customer => customer.Id).Select(customer => customer.Id).ToArray();
                int[] excluded = customers.Where(customer => !customer.Email.Contains(""))
                    .OrderBy(customer => customer.Id).Select(customer => customer.Id).ToArray();

                Assert.Equal(new[] { 1, 2, 4, 5 }, matches);
                Assert.Equal(new[] { 3 }, excluded);
            });

        /// <summary>Empty searches preserve both the requested offset and a null receiver.</summary>
        [Fact]
        public void IndexOfEmptyPreservesNullAndStartIndex()
            => this.WithCustomers(customers =>
            {
                int?[] indices = customers.OrderBy(customer => customer.Id)
                    .Select(customer => (int?)customer.Email.IndexOf("")).ToArray();
                int?[] offsets = customers.Where(customer => customer.Id == 1 || customer.Id == 3)
                    .OrderBy(customer => customer.Id)
                    .Select(customer => (int?)customer.Email.IndexOf("", 2)).ToArray();

                Assert.Equal(new int?[] { 0, 0, null, 0, 0 }, indices);
                Assert.Equal(new int?[] { 2, null }, offsets);
            });

        /// <summary>An empty row must never return the preceding row's final character.</summary>
        [Fact]
        public void EmptyInputReturnsDefaultCharacterAndNullInputReturnsNull()
            => this.WithCustomers(customers =>
            {
                (char?, char?)[] characters = customers.OrderBy(customer => customer.Id)
                    .Select(customer => new ValueTuple<char?, char?>(
                        (char?)customer.Email.FirstOrDefault(),
                        (char?)customer.Email.LastOrDefault()))
                    .ToArray();

                (char?, char?)[] expected = [('B', 'r'), ('\0', '\0'), (null, null), ('x', 'x'), ('\0', '\0')];
                Assert.Equal(expected, characters);
            });

        private void WithCustomers(Action<IQueryable<Customer>> verify)
        {
            DbContextOptions<BoundaryContext> options = base.CreateOptionsBuilder<BoundaryContext>().Options;
            using BoundaryContext context = new BoundaryContext(options);
            IRelationalDatabaseCreator creator = context.GetService<IRelationalDatabaseCreator>();
            creator.CreateTables();
            try
            {
                string[] inputs = ["Bar", string.Empty, null, "x", string.Empty];
                for (int index = 0; index < inputs.Length; index++)
                {
                    Customer row = new Customer { Id = index + 1, Name = "Boundary", Email = inputs[index] };
                    context.Add(row);
                }

                context.SaveChanges();
                context.ChangeTracker.Clear();
                IQueryable<Customer> customers = context.Set<Customer>();
                verify(customers);
            }
            finally
            {
                context.Database.ExecuteSqlRaw("DROP TABLE PUB.STRING_BOUNDARY_TEST_PROVIDER");
            }
        }

        private sealed class BoundaryContext(DbContextOptions<BoundaryContext> options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                base.OnModelCreating(modelBuilder);
                // The shared customer table uses CHARACTER(100), which pads even empty strings.
                modelBuilder.Entity<Customer>(entity =>
                {
                    entity.ToTable("STRING_BOUNDARY_TEST_PROVIDER", "PUB");
                    entity.Ignore(customer => customer.Orders);
                    entity.Property(customer => customer.Email).HasColumnType("varchar(100)");
                });
            }
        }
    }
}
