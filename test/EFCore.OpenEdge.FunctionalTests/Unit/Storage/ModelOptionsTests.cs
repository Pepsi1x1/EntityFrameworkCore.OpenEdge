using EFCore.OpenEdge.FunctionalTests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage
{
    /// <summary>Tests metadata without establishing a connection.</summary>
    public sealed class ModelOptionsTests
    {
        /// <summary>Using a second owner must not reuse the first owner's relational model.</summary>
        [Fact]
        public void ModelCacheDistinguishesDefaultSchemas()
        {
            // Reference identity depends on cache residency. Give all three
            // contexts the same cache without competing with other test models.
            using MemoryCache cache = new MemoryCache(new MemoryCacheOptions());
            using StorageContext first = CreateContext("FirstOwner", cache);
            using StorageContext second = CreateContext("SecondOwner", cache);
            using StorageContext again = CreateContext("FirstOwner", cache);
            Assert.NotSame(first.Model, second.Model);
            Assert.Same(first.Model, again.Model);
            Assert.Equal("SecondOwner", second.Model.GetDefaultSchema());
            Assert.Equal(32, second.Model.GetMaxIdentifierLength());
            string script = second.Database.GenerateCreateScript();
            Assert.Contains("\"SecondOwner\".\"STORAGE_TEST_PROVIDER\"", script);
            Assert.Contains("decimal(17,4)", script);
            Assert.Contains("CREATE INDEX", script);
            Assert.DoesNotContain("CREATE SCHEMA", script);
        }

        private static StorageContext CreateContext(string owner, IMemoryCache cache)
        {
            DbContextOptions<StorageContext> options = new DbContextOptionsBuilder<StorageContext>()
                .UseMemoryCache(cache)
                .UseOpenEdge("DSN=Offline", owner)
                .Options;
            return new StorageContext(options);
        }
    }
}
