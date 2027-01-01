using System;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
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
            // Keep every upstream row and assertion. OpenEdge timestamps store milliseconds
            // and the ODBC TIME wire type exposes whole seconds. Use those precisions for
            // both the seed and EF's independent in-memory reference data.
            BasicTypesData data = new BasicTypesData();
            foreach (BasicTypesEntity entity in data.BasicTypesEntities)
            {
                entity.DateTime = Truncate(entity.DateTime);
                entity.DateTimeOffset = Truncate(entity.DateTimeOffset);
                entity.TimeOnly = Truncate(entity.TimeOnly);
                entity.TimeSpan = Truncate(entity.TimeSpan);
            }

            foreach (NullableBasicTypesEntity entity in data.NullableBasicTypesEntities)
            {
                entity.DateTime = entity.DateTime is DateTime date ? Truncate(date) : null;
                entity.DateTimeOffset = entity.DateTimeOffset is DateTimeOffset offset ? Truncate(offset) : null;
                entity.TimeOnly = entity.TimeOnly is TimeOnly time ? Truncate(time) : null;
                entity.TimeSpan = entity.TimeSpan is TimeSpan duration ? Truncate(duration) : null;
            }

            return data;
        }

        private static DateTime Truncate(DateTime value)
            => value.AddTicks(-(value.Ticks % TimeSpan.TicksPerMillisecond));

        private static DateTimeOffset Truncate(DateTimeOffset value)
            => value.AddTicks(-(value.Ticks % TimeSpan.TicksPerMillisecond));

        private static TimeOnly Truncate(TimeOnly value)
            => new TimeOnly(value.Ticks - value.Ticks % TimeSpan.TicksPerSecond);

        private static TimeSpan Truncate(TimeSpan value)
            => new TimeSpan(value.Ticks - value.Ticks % TimeSpan.TicksPerSecond);
    }
}
