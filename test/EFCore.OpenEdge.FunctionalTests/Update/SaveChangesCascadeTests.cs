using System;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Update;

/// <summary>Checks SaveChanges referential actions on a graph without tracked dependents.</summary>
[Collection("OpenEdge database")]
public sealed class SaveChangesCascadeTests : OpenEdgeTestBase
{
    /// <summary>Unloaded rows follow composite keys, and stale deletes leave them untouched.</summary>
    [Fact]
    public async Task ChecksConcurrencyAndOrphansDescendantsBeforeDeletingChildren()
    {
        await using CascadeContext context = this.CreateContext();
        await context.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        try
        {
            await SeedAsync(context);
            // Only the primary key and original concurrency token are known on this stub.
            // The missing alternate-key component must come from the stored parent.
            context.Remove(new Parent { Id = 1, Revision = 8 });
            await using (IDbContextTransaction transaction = await context.Database.BeginTransactionAsync())
            {
                await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => context.SaveChangesAsync());
                await AssertGraphIntactAsync(context);
                await transaction.RollbackAsync();
            }

            context.ChangeTracker.Clear();
            context.Remove(new Parent { Id = 1, Revision = 9 });
            Assert.Single(context.ChangeTracker.Entries());
            int affected = await context.SaveChangesAsync();
            Assert.Equal(1, affected);
            Assert.False(await context.Set<Parent>().AnyAsync());
            Assert.False(await context.Set<Child>().AnyAsync());
            Assert.Null((await context.Set<Leaf>().SingleAsync()).ChildId);
        }
        finally
        {
            await DropTablesAsync(context);
        }
    }

    /// <summary>A restrictive foreign key still blocks deletion and rolls back the earlier statements.</summary>
    [Fact]
    public async Task RollsBackWhenAnotherRelationshipRestrictsTheDelete()
    {
        await using CascadeContext context = this.CreateContext();
        await context.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        try
        {
            await SeedAsync(context);
            context.Add(new Blocker { Id = 4, ParentId = 1 });
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();
            context.Remove(new Parent { Id = 1, Revision = 9 });

            context.Database.AutoTransactionBehavior = AutoTransactionBehavior.Never;
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
            Assert.Contains("transaction", error.Message);
            context.Database.AutoTransactionBehavior = AutoTransactionBehavior.WhenNeeded;
            DbUpdateException failure = Assert.Throws<DbUpdateException>(() => context.SaveChanges());
            Assert.Contains("17147", failure.InnerException?.Message);
            await AssertGraphIntactAsync(context);
        }
        finally
        {
            await DropTablesAsync(context);
        }
    }

    private CascadeContext CreateContext()
        => new CascadeContext(base.CreateOptionsBuilder<CascadeContext>().Options);

    private static async Task SeedAsync(CascadeContext context)
    {
        context.Add(new Parent { Id = 1, TenantId = 6, Revision = 9 });
        context.Add(new Child { Id = 2, ParentId = 1, TenantId = 6 });
        context.Add(new Leaf { Id = 3, ChildId = 2 });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
    }

    private static async Task AssertGraphIntactAsync(CascadeContext context)
    {
        Assert.Equal(9, (await context.Set<Parent>().AsNoTracking().SingleAsync()).Revision);
        Assert.Equal(1, (await context.Set<Child>().AsNoTracking().SingleAsync()).ParentId);
        Assert.Equal(2, (await context.Set<Leaf>().AsNoTracking().SingleAsync()).ChildId);
    }

    private static async Task DropTablesAsync(CascadeContext context)
    {
        await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.EF_CASCADE_LEAF");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.EF_CASCADE_CHILD");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.EF_CASCADE_BLOCKER");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.EF_CASCADE_PARENT");
    }

    private sealed class CascadeContext(DbContextOptions<CascadeContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Parent>().ToTable("EF_CASCADE_PARENT", "PUB").Property(e => e.Revision).IsConcurrencyToken();
            modelBuilder.Entity<Child>().ToTable("EF_CASCADE_CHILD", "PUB")
                .HasOne<Parent>().WithMany()
                .HasPrincipalKey(e => new { e.Id, e.TenantId })
                .HasForeignKey(e => new { e.ParentId, e.TenantId })
                .Metadata.UseOpenEdgeSaveChangesCascade(DeleteBehavior.Cascade);
            modelBuilder.Entity<Leaf>().ToTable("EF_CASCADE_LEAF", "PUB")
                .HasOne<Child>().WithMany().HasForeignKey(e => e.ChildId)
                .Metadata.UseOpenEdgeSaveChangesCascade(DeleteBehavior.SetNull);
            modelBuilder.Entity<Blocker>().ToTable("EF_CASCADE_BLOCKER", "PUB")
                .HasOne<Parent>().WithMany().HasForeignKey(e => e.ParentId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    private sealed class Parent
    {
        public int Id { get; set; }
        public int TenantId { get; set; }
        public int Revision { get; set; }
    }

    private sealed class Child
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
        public int TenantId { get; set; }
    }

    private sealed class Leaf
    {
        public int Id { get; set; }
        public int? ChildId { get; set; }
    }

    private sealed class Blocker
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
    }
}
