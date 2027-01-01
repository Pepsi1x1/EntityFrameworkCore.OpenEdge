using System;
using System.Collections.Generic;
using System.Linq;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.TestModels.ManyToManyModel;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the ManyToManyTracking model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeManyToManyTrackingFixture : Microsoft.EntityFrameworkCore.ManyToManyTrackingRelationalTestBase<OpenEdgeManyToManyTrackingFixture>.ManyToManyTrackingRelationalFixture, ITestSqlLoggerFactory
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public TestSqlLoggerFactory TestSqlLoggerFactory => (TestSqlLoggerFactory)base.ListLoggerFactory;

    internal Dictionary<string, DeleteBehavior> ExpectedDeleteBehaviors { get; private set; } = [];

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);

        // Snapshot the upstream model before configuring OpenEdge. The EF assertion
        // compares these expectations with the finalized model's delete behaviors.
        IMutableSkipNavigation[] cascades = modelBuilder.Model.GetEntityTypes()
            .SelectMany(entity => entity.GetDeclaredSkipNavigations())
            .Where(navigation => navigation.ForeignKey?.DeleteBehavior == DeleteBehavior.Cascade)
            .ToArray();
        this.ExpectedDeleteBehaviors = cascades.ToDictionary(
            navigation => $"{navigation.DeclaringEntityType.ShortName()}.{navigation.Name}",
            _ => DeleteBehavior.ClientCascade, StringComparer.Ordinal);

        // Unloaded join rows need a transactional SaveChanges action because
        // OpenEdge foreign keys restrict direct deletes.
        foreach (IMutableSkipNavigation navigation in cascades)
        {
            IMutableForeignKey key = navigation.ForeignKey!;
            key.UseOpenEdgeSaveChangesCascade(DeleteBehavior.Cascade);
            Assert.Equal(DeleteBehavior.Cascade, key["OpenEdge:SaveChangesAction"]);
        }

        // The tracking specifications expect omitted join payloads to come
        // from the database and explicit payload values to survive inserts.
        modelBuilder.Entity<JoinOneSelfPayload>().Property(join => join.Payload)
            .HasDefaultValueSql("SYSTIMESTAMP");
        modelBuilder.Entity<UnidirectionalJoinOneSelfPayload>().Property(join => join.Payload)
            .HasDefaultValueSql("SYSTIMESTAMP");

        modelBuilder.Entity<JoinOneToThreePayloadFull>().Property(join => join.Payload)
            .HasDefaultValue("Generated");
        modelBuilder.Entity<UnidirectionalJoinOneToThreePayloadFull>().Property(join => join.Payload)
            .HasDefaultValue("Generated");
        modelBuilder.SharedTypeEntity<Dictionary<string, object>>("JoinOneToThreePayloadFullShared")
            .IndexerProperty<string>("Payload").HasDefaultValue("Generated");
        modelBuilder.SharedTypeEntity<Dictionary<string, object>>("UnidirectionalJoinOneToThreePayloadFullShared")
            .IndexerProperty<string>("Payload").HasDefaultValue("Generated");
    }
}
