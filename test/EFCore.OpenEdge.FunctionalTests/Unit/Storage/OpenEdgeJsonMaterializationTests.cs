using System;
using System.IO;
using System.Linq.Expressions;
using System.Text;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage
{
    /// <summary>Checks the JSON read expression used by both dynamic and precompiled queries.</summary>
    public sealed class OpenEdgeJsonMaterializationTests
    {
        /// <summary>Existing full-width VARCHAR columns can be mapped to JSON in place.</summary>
        [Fact]
        public void FullWidthJsonRetainsStringColumnType()
        {
            DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline").Options;
            using DbContext context = new DbContext(options);
            IRelationalTypeMappingSource mappings = context.GetService<IRelationalTypeMappingSource>();
            string type = mappings.GetMapping(typeof(string)).StoreType;
            RelationalTypeMapping json = mappings.FindMapping(typeof(JsonTypePlaceholder), storeTypeName: type);

            Assert.IsType<OpenEdgeJsonTypeMapping>(json);
            Assert.Equal("VARCHAR(31995)", type);
            Assert.Equal(type, json.StoreType);
            Assert.Equal(31995, json.Size);
        }

        /// <summary>Precompiled application code must be able to call the materializer directly.</summary>
        [Fact]
        public void GeneratedReaderUsesPublicMethodAndReturnsUtf8()
        {
            DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline").Options;
            using DbContext context = new DbContext(options);
            IRelationalTypeMappingSource mappings = context.GetService<IRelationalTypeMappingSource>();
            RelationalTypeMapping mapping = mappings.GetMapping(typeof(JsonTypePlaceholder));
            const string JSON = "{\"text\":\"東京\"}";
            MethodCallExpression read = Assert.IsAssignableFrom<MethodCallExpression>(
                mapping.CustomizeDataReaderExpression(Expression.Constant(JSON)));

            Assert.True(read.Method.IsPublic);
            Assert.True(read.Method.DeclaringType.IsVisible);
            using MemoryStream data = Expression.Lambda<Func<MemoryStream>>(read).Compile()();
            Assert.Equal(Encoding.UTF8.GetBytes(JSON), data.ToArray());
        }

        /// <summary>An empty CLOB cannot represent a JSON document.</summary>
        [Fact]
        public void RejectsEmptyDocument()
            => Assert.Throws<InvalidOperationException>(() => OpenEdgeJsonTypeMapping.ReadDocument(string.Empty));
    }
}
