using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestModels;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Provides an isolated OpenEdge store for ChangedChanging relationship fixup.</summary>
public sealed class OpenEdgeMonsterChangedChangingFixture
    : MonsterFixupTestBase<OpenEdgeMonsterChangedChangingFixture>.MonsterFixupChangedChangingFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => OpenEdgePhotoStorage.Configure(base.AddOptions(builder));

    /// <inheritdoc />
    protected override object? GetAdditionalModelCacheKey(DbContext context)
        => OpenEdgeTestSchema.GetModelCacheKey(context);

    /// <inheritdoc />
    protected override void OnModelCreating<TMessage, TProduct, TProductPhoto, TProductReview, TComputerDetail, TDimensions>(
        ModelBuilder builder)
    {
        base.OnModelCreating<TMessage, TProduct, TProductPhoto, TProductReview, TComputerDetail, TDimensions>(builder);

        // Generate only the numeric component of each composite key through the store's sequence convention.
        builder.Entity<TMessage>().Property(message => message.MessageId).ValueGeneratedOnAdd();
        builder.Entity<TProductPhoto>().Property(photo => photo.PhotoId).ValueGeneratedOnAdd();
        builder.Entity<TProductPhoto>().Property(photo => photo.Photo).UseOpenEdgeByteAccess(8000);
        builder.Entity<ChangedChangingMonsterContext.SupplierLogo>().Property(item => item.Logo).UseOpenEdgeByteAccess(8000);
        builder.Entity<TProductReview>().Property(review => review.ReviewId).ValueGeneratedOnAdd();
    }
}
