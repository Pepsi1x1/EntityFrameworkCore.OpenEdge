using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Provides an isolated OpenEdge store for ChangedChanging relationship fixup.</summary>
public sealed class OpenEdgeMonsterChangedChangingFixture
    : MonsterFixupTestBase<OpenEdgeMonsterChangedChangingFixture>.MonsterFixupChangedChangingFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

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
        builder.Entity<TProductReview>().Property(review => review.ReviewId).ValueGeneratedOnAdd();
    }
}
