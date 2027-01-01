using Microsoft.EntityFrameworkCore;
using Library = Microsoft.EntityFrameworkCore.SingletonInterceptorsTestBase<EFCore.OpenEdge.SpecificationTests.Infrastructure.OpenEdgeLibraryContext>;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Uses the standard library model for materialization interceptors.</summary>
public sealed class OpenEdgeLibraryContext(DbContextOptions options)
    : Library.LibraryContext(options)
{
    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // EF's materialization cases exercise the owned collection both with its owner
        // and in a filtered projection. The setting key identifies each row within its owner.
        modelBuilder.Entity<Library.TestEntity30244>().OwnsMany(entity => entity.Settings, settings =>
        {
            const string OWNER_ID = "OwnerId";
            settings.WithOwner().HasForeignKey(OWNER_ID);
            settings.HasKey(OWNER_ID, nameof(Library.KeyValueSetting30244.Key));
        });
    }
}
