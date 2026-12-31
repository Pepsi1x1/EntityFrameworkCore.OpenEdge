using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using EntityFrameworkCore.OpenEdge.Infrastructure.Internal;

namespace EntityFrameworkCore.OpenEdge.Infrastructure
{
    /// <summary>Configures relational settings for OpenEdge contexts.</summary>
    public sealed class OpenEdgeDbContextOptionsBuilder(DbContextOptionsBuilder builder)
        : RelationalDbContextOptionsBuilder<OpenEdgeDbContextOptionsBuilder, OpenEdgeOptionsExtension>(builder)
    {
        /// <summary>Sets the database owner used for unqualified entity tables.</summary>
        public OpenEdgeDbContextOptionsBuilder DefaultSchema(string schema)
        {
            System.ArgumentException.ThrowIfNullOrWhiteSpace(schema);
            return base.WithOption(extension => extension.WithDefaultSchema(schema));
        }
    }
}
