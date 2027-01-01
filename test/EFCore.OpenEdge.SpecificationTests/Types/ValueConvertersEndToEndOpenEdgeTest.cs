using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Types
{
    /// <summary>Runs EF Core's ValueConvertersEndToEnd specification against OpenEdge.</summary>
    public sealed class ValueConvertersEndToEndOpenEdgeTest(ValueConvertersEndToEndOpenEdgeTest.ValueConvertersEndToEndOpenEdgeFixture fixture)
        : ValueConvertersEndToEndTestBase<ValueConvertersEndToEndOpenEdgeTest.ValueConvertersEndToEndOpenEdgeFixture>(fixture)
    {
        /// <summary>Configures the OpenEdge test database for this specification.</summary>
        public sealed class ValueConvertersEndToEndOpenEdgeFixture : ValueConvertersEndToEndFixtureBase
        {
            protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

            protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
            {
                base.OnModelCreating(modelBuilder, context);

                // Use VARBINARY for the UTF-32 conversions. OpenEdge BLOBs turn empty binary values into NULL.
                EntityTypeBuilder<ConvertingEntity> entity = modelBuilder.Entity<ConvertingEntity>();
                entity.Property(value => value.StringToBytes).HasMaxLength(1024);
                entity.Property(value => value.NullableStringToBytes).HasMaxLength(1024);
                entity.Property(value => value.StringToNullableBytes).HasMaxLength(1024);
                entity.Property(value => value.NullableStringToNullableBytes).HasMaxLength(1024);
            }
        }
    }
}
