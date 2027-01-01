using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update;

/// <summary>Verifies relationship-specific configuration before creating tables.</summary>
public sealed class SaveChangesCascadeConfigurationTests
{
    /// <summary>The store retains a restrictive key and EF can still process tracked entities.</summary>
    [Theory]
    [InlineData(DeleteBehavior.Cascade, DeleteBehavior.ClientCascade)]
    [InlineData(DeleteBehavior.SetNull, DeleteBehavior.ClientSetNull)]
    public void SelectsTheMatchingClientBehavior(DeleteBehavior action, DeleteBehavior clientBehavior)
    {
        IMutableForeignKey key = CreateRelationship();
        key.UseOpenEdgeSaveChangesCascade(action);
        Assert.Equal(clientBehavior, key.DeleteBehavior);
    }

    /// <summary>A required relationship cannot be orphaned even if its CLR foreign key is nullable.</summary>
    [Fact]
    public void RejectsRequiredSetNull()
    {
        IMutableForeignKey key = CreateRelationship(required: true);
        Assert.True(key.IsRequired);
        Assert.Throws<InvalidOperationException>(() => key.UseOpenEdgeSaveChangesCascade(DeleteBehavior.SetNull));
    }

    /// <summary>Every component must allow NULL, including a shared tenant column.</summary>
    [Fact]
    public void RejectsPartiallyNullableCompositeSetNull()
    {
        ModelBuilder builder = new ModelBuilder();
        builder.Entity<Parent>().HasKey(e => new { e.TenantId, e.Id });
        builder.Entity<Child>().HasKey(e => e.Id);
        IMutableForeignKey key = builder.Entity<Child>().HasOne<Parent>().WithMany()
            .HasForeignKey(e => new { e.TenantId, e.ParentId }).IsRequired(false).Metadata;
        Assert.False(key.IsRequired);
        Assert.False(key.Properties[0].IsNullable);
        Assert.True(key.Properties[1].IsNullable);
        Assert.Throws<InvalidOperationException>(() => key.UseOpenEdgeSaveChangesCascade(DeleteBehavior.SetNull));
    }

    /// <summary>Client-only actions are outside the supported store actions.</summary>
    [Fact]
    public void RejectsInvalidAction()
    {
        IMutableForeignKey key = CreateRelationship();
        Assert.Throws<ArgumentOutOfRangeException>(() => key.UseOpenEdgeSaveChangesCascade(DeleteBehavior.ClientNoAction));
    }

    /// <summary>Recursive cascades cannot be reduced to a finite join path.</summary>
    [Fact]
    public void RejectsSelfReferences()
    {
        ModelBuilder builder = new ModelBuilder();
        builder.Entity<Child>().HasKey(e => e.Id);
        IMutableForeignKey key = builder.Entity<Child>().HasOne<Child>().WithMany().HasForeignKey(e => e.ParentId).Metadata;
        Assert.Throws<NotSupportedException>(() => key.UseOpenEdgeSaveChangesCascade(DeleteBehavior.Cascade));
    }

    private static IMutableForeignKey CreateRelationship(bool required = false)
    {
        ModelBuilder builder = new ModelBuilder();
        builder.Entity<Parent>().HasKey(e => e.Id);
        builder.Entity<Child>().HasKey(e => e.Id);
        return builder.Entity<Child>().HasOne<Parent>().WithMany().HasForeignKey(e => e.ParentId).IsRequired(required).Metadata;
    }

    private sealed class Parent
    {
        public int Id { get; set; }
        public int TenantId { get; set; }
    }

    private sealed class Child
    {
        public int Id { get; set; }
        public int TenantId { get; set; }
        public int? ParentId { get; set; }
    }
}
