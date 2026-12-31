using EFCore.OpenEdge.FunctionalTests.Integration;
using Microsoft.EntityFrameworkCore;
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
            using StorageContext first = CreateContext("FirstOwner");
            using StorageContext second = CreateContext("SecondOwner");
            using StorageContext again = CreateContext("FirstOwner");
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

        private static StorageContext CreateContext(string owner)
        {
            DbContextOptions<StorageContext> options = new DbContextOptionsBuilder<StorageContext>()
                .UseOpenEdge("DSN=Offline", owner)
                .Options;
            return new StorageContext(options);
        }
    }
}
