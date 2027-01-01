// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../EFCore-LICENSE.txt.
// Defaults adapted from dotnet/efcore v11.0.1, test/EFCore.Sqlite.FunctionalTests/GraphUpdates/GraphUpdatesSqliteTestBase.cs.

using EFCore.OpenEdge.SpecificationTests.Fixtures;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core GraphUpdates specifications on OpenEdge.</summary>
public sealed class GraphUpdatesOpenEdgeTest(OpenEdgeGraphUpdatesFixture fixture)
    : GraphUpdatesTestBase<OpenEdgeGraphUpdatesFixture>(fixture)
{
    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => OpenEdgeTestHelpers.EnlistContext(facade, transaction);

    // The upstream entity types are protected members of this test base.
    internal static void ConfigureStoreGeneration(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AccessState>(b =>
        {
            b.Property(e => e.AccessStateId).ValueGeneratedNever();
            b.HasData(new AccessState { AccessStateId = 1 });
        });

        modelBuilder.Entity<Cruiser>(b =>
        {
            b.Property(e => e.IdUserState).HasDefaultValue(1);
            b.HasOne(e => e.UserState).WithMany(e => e.Users).HasForeignKey(e => e.IdUserState);
        });

        modelBuilder.Entity<AccessStateWithSentinel>(b =>
        {
            b.Property(e => e.AccessStateWithSentinelId).ValueGeneratedNever();
            b.HasData(new AccessStateWithSentinel { AccessStateWithSentinelId = 1 });
        });

        modelBuilder.Entity<CruiserWithSentinel>(b =>
        {
            b.Property(e => e.IdUserState).HasDefaultValue(1).HasSentinel(667);
            b.HasOne(e => e.UserState).WithMany(e => e.Users).HasForeignKey(e => e.IdUserState);
        });

        modelBuilder.Entity<SomethingOfCategoryA>().Property<int>("CategoryId").HasDefaultValue(1);
        modelBuilder.Entity<SomethingOfCategoryB>().Property(e => e.CategoryId).HasDefaultValue(2);
        modelBuilder.Entity<CompositeKeyWith<int>>().Property(e => e.PrimaryGroup).HasDefaultValue(1).HasSentinel(1);
        modelBuilder.Entity<CompositeKeyWith<bool>>().Property(e => e.PrimaryGroup).HasDefaultValue(true);
        modelBuilder.Entity<CompositeKeyWith<bool?>>().Property(e => e.PrimaryGroup).HasDefaultValue(true);
    }
}
