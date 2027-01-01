using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update;

/// <summary>Models a parent with two dependent tables, one of which references its sibling.</summary>
internal sealed class BulkDeleteContext : DbContext
{
    internal BulkDeleteContext(BulkDeleteConnection connection)
        : base(new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline", "PUB").Options)
        => this.Database.SetDbConnection(connection);

    internal IQueryable<Dictionary<string, object>> Parents => this.Set<Dictionary<string, object>>("Parents");
    internal IQueryable<Dictionary<string, object>> Children => this.Set<Dictionary<string, object>>("Children");

    protected override void OnModelCreating(ModelBuilder builder)
    {
        AddTable(builder, "Parents");
        EntityTypeBuilder children = AddTable(builder, "Children");
        EntityTypeBuilder notes = AddTable(builder, "Notes");
        Cascade(children);
        Cascade(notes);
        notes.Property<int?>("ChildId");
        notes.HasOne("Children", null).WithMany().HasForeignKey("ChildId");
    }

    private static EntityTypeBuilder AddTable(ModelBuilder builder, string name)
    {
        EntityTypeBuilder entity = builder.Entity(name).ToTable(name);
        entity.Property<int>("Id");
        entity.HasKey("Id");
        return entity;
    }

    private static void Cascade(EntityTypeBuilder dependent)
    {
        dependent.Property<int>("ParentId");
        IMutableForeignKey relationship = dependent.HasOne("Parents", null).WithMany().HasForeignKey("ParentId")
            .OnDelete(DeleteBehavior.ClientCascade).Metadata;
        relationship.UseOpenEdgeBulkDeleteCascade();
    }
}
