using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Update
{
    /// <summary>Verifies separate-table owned collections and nullable set projections on OpenEdge.</summary>
    [Collection("OpenEdge database")]
    public sealed class OwnedCollectionTests : OpenEdgeTestBase
    {
        /// <summary>Owned rows are removed by the change tracker before the principal is deleted.</summary>
        [Fact]
        public async Task RemovingAggregateDeletesTrackedChildrenAsync()
        {
            DbContextOptions<AccountContext> options = base.CreateOptionsBuilder<AccountContext>().Options;
            await using AccountContext context = new AccountContext(options);
            IRelationalDatabaseCreator creator = context.GetService<IRelationalDatabaseCreator>();
            await creator.CreateTablesAsync();
            try
            {
                Account account = new Account { Id = 1, Name = "Primary" };
                account.Entries.Add(new AccountEntry { Line = 1 });
                account.Entries.Add(new AccountEntry { Line = 2 });
                context.Add(account);
                await context.SaveChangesAsync();
                Assert.Equal(7, account.Kind);
                Assert.Equal("Active", account.Status);
                context.ChangeTracker.Clear();

                Account loaded = await context.Set<Account>().SingleAsync();
                Assert.Equal(2, loaded.Entries.Count);
                context.Remove(loaded);
                Assert.Equal(3, await context.SaveChangesAsync());
                Assert.Empty(await context.Set<Account>().ToListAsync());
            }
            finally
            {
                await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.ENTRY_TEST_PROVIDER");
                await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.ACCOUNT_TEST_PROVIDER");
            }
        }

        /// <summary>OpenEdge needs an explicit type for NULL in a UNION ALL branch.</summary>
        [Fact]
        public void SetProjectionCastsNullToTheMappedType()
        {
            DbContextOptions<AccountContext> options = base.CreateOptionsBuilder<AccountContext>().Options;
            using AccountContext context = new AccountContext(options);
            IQueryable<Account> accounts = context.Set<Account>();
            IQueryable<string> names = accounts.Select(account => account.Name);
            IQueryable<string> missing = accounts.Select(account => (string)null);

            string sql = names.Concat(missing).ToQueryString();

            Assert.Contains("CAST(NULL AS", sql);
        }

        private sealed class Account
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public string Status { get; set; }
            public int Kind { get; set; }
            public List<AccountEntry> Entries { get; } = [];
        }

        private sealed class AccountEntry
        {
            public int Line { get; set; }
        }

        private sealed class AccountContext(DbContextOptions<AccountContext> options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                base.OnModelCreating(modelBuilder);
                modelBuilder.Entity<Account>(account =>
                {
                    account.ToTable("ACCOUNT_TEST_PROVIDER", "PUB");
                    account.Property(value => value.Id).ValueGeneratedNever();
                    account.Property(value => value.Kind).HasComputedColumnSql("7");
                    account.Property(value => value.Status).IsRequired(false).HasDefaultValue("Active");
                    account.OwnsMany(value => value.Entries, entries =>
                    {
                        entries.ToTable("ENTRY_TEST_PROVIDER", "PUB");
                        entries.WithOwner().HasForeignKey("AccountId");
                        entries.HasKey("AccountId", nameof(AccountEntry.Line));
                        entries.Property(value => value.Line).ValueGeneratedNever();
                    });
                });
            }
        }
    }
}
