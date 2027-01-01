using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Metadata
{
    /// <summary>Verifies truncation when several generated identifiers share the same prefix.</summary>
    public sealed class OpenEdgeIdentifierTests
    {
        /// <summary>Both self references need separate constraints on the same table.</summary>
        [Fact]
        public void TruncatedSelfReferencesGetSeparateConstraintNames()
        {
            using LongIdentifierContext context = new LongIdentifierContext();
            IEntityType type = context.Model.FindEntityType(LongIdentifierContext.TABLE);
            string[] names = type.GetForeignKeys().Select(key => key.GetConstraintName()).ToArray();

            Assert.Equal(2, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(names, name => Assert.InRange(name.Length, 1, 32));
        }

        /// <summary>Truncated column names remain unique without replacing model configuration.</summary>
        [Fact]
        public void TruncatedPropertiesKeepDistinctColumnsAndPreserveExplicitNames()
        {
            using LongIdentifierContext context = new LongIdentifierContext();
            IEntityType type = context.Model.FindEntityType(LongIdentifierContext.TABLE);
            StoreObjectIdentifier table = StoreObjectIdentifier.Table(type.GetTableName(), type.GetSchema());
            string[] columns = type.GetProperties().Select(property => property.GetColumnName(table)).ToArray();

            Assert.Equal(columns.Length, columns.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Contains("ExplicitName", columns);
            Assert.All(columns, column => Assert.InRange(column.Length, 1, 32));
        }
    }
}
