using System;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.Translations;
using Microsoft.EntityFrameworkCore.TestModels.BasicTypesModel;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>
    /// Runs EF Core's basic types model and assertions against OpenEdge.
    /// </summary>
    public class OpenEdgeBasicTypesQueryFixture : BasicTypesQueryFixtureBase, ITestSqlLoggerFactory
    {
        /// <summary>Capacity in bytes for the bounded binary columns in the basic types model.</summary>
        protected const int BYTE_ARRAY_LENGTH = 512;

        private BasicTypesData? _data;

        /// <inheritdoc />
        protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

        /// <inheritdoc />
        public TestSqlLoggerFactory TestSqlLoggerFactory => (TestSqlLoggerFactory)base.ListLoggerFactory;

        /// <inheritdoc />
        protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
        {
            base.OnModelCreating(modelBuilder, context);

            // Binary scalar functions require VARBINARY rather than a streamed BLOB.
            modelBuilder.Entity<BasicTypesEntity>().Property(entity => entity.ByteArray).HasMaxLength(BYTE_ARRAY_LENGTH);
            modelBuilder.Entity<NullableBasicTypesEntity>().Property(entity => entity.ByteArray).HasMaxLength(BYTE_ARRAY_LENGTH);

            // ODBC TIME has whole-second precision. The opt-in BIGINT converters
            // round-trip the upstream clock and duration values without truncation.
            modelBuilder.Entity<BasicTypesEntity>().Property(entity => entity.TimeOnly).HasConversion<long>();
            modelBuilder.Entity<BasicTypesEntity>().Property(entity => entity.TimeSpan).HasConversion<long>();
            modelBuilder.Entity<NullableBasicTypesEntity>().Property(entity => entity.TimeOnly).HasConversion<long>();
            modelBuilder.Entity<NullableBasicTypesEntity>().Property(entity => entity.TimeSpan).HasConversion<long>();

            modelBuilder.Entity<BasicTypesEntity>().Property(entity => entity.DateTimeOffset)
                .HasConversion<OpenEdgeDateTimeOffsetConverter>();
            modelBuilder.Entity<NullableBasicTypesEntity>().Property(entity => entity.DateTimeOffset)
                .HasConversion<OpenEdgeDateTimeOffsetConverter>();
        }

        /// <inheritdoc />
        protected override Task SeedAsync(BasicTypesContext context)
        {
            BasicTypesData data = CreateData();
            context.AddRange(data.BasicTypesEntities);
            context.AddRange(data.NullableBasicTypesEntities);
            return context.SaveChangesAsync();
        }

        /// <inheritdoc />
        public override ISetSource GetExpectedData() => this._data ??= CreateData();

        private static BasicTypesData CreateData()
        {
            // Keep every upstream row and assertion. Only native timestamps require
            // millisecond precision in the seed and the in-memory reference data.
            BasicTypesData data = new BasicTypesData();
            foreach (BasicTypesEntity entity in data.BasicTypesEntities)
            {
                entity.DateTime = Truncate(entity.DateTime);
            }

            foreach (NullableBasicTypesEntity entity in data.NullableBasicTypesEntities)
            {
                entity.DateTime = entity.DateTime is DateTime date ? Truncate(date) : null;
            }

            return data;
        }

        private static DateTime Truncate(DateTime value)
            => value.AddTicks(-(value.Ticks % TimeSpan.TicksPerMillisecond));
    }
}
