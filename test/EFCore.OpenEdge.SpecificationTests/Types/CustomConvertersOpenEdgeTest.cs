using System;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Types
{
    /// <summary>Runs EF Core's CustomConverters specification against OpenEdge.</summary>
    public sealed class CustomConvertersOpenEdgeTest(CustomConvertersOpenEdgeTest.CustomConvertersOpenEdgeFixture fixture)
        : CustomConvertersTestBase<CustomConvertersOpenEdgeTest.CustomConvertersOpenEdgeFixture>(fixture)
    {
        /// <summary>Configures the OpenEdge test database for this specification.</summary>
        public sealed class CustomConvertersOpenEdgeFixture : CustomConvertersFixtureBase
        {
            protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

            public override bool StrictEquality => true;
            public override int IntegerPrecision => 64;
            public override bool SupportsAnsi => true;
            public override bool SupportsUnicodeToAnsiConversion => false;
            public override bool SupportsLargeStringComparisons => true;
            public override bool SupportsBinaryKeys => true;
            public override bool SupportsDecimalComparisons => true;
            public override DateTime DefaultDateTime => DateTime.MinValue;
            public override bool PreservesDateTimeKind => false;

            protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
            {
                base.OnModelCreating(modelBuilder, context);

                // Keep EF's relationship fixup consistent with the case-insensitive SQL key and foreign key.
                CaseInsensitiveValueComparer comparer = new CaseInsensitiveValueComparer();
                modelBuilder.Entity<StringKeyDataType>().Property(value => value.Id)
                    .UseCollation("I").Metadata.SetValueComparer(comparer);
                modelBuilder.Entity<StringForeignKeyDataType>().Property(value => value.StringKeyDataTypeId)
                    .UseCollation("I").Metadata.SetValueComparer(comparer);
            }

            protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
            {
                base.ConfigureConventions(configurationBuilder);
                OpenEdgeDataTypeConventions.Configure(configurationBuilder);
            }
        }
    }
}
