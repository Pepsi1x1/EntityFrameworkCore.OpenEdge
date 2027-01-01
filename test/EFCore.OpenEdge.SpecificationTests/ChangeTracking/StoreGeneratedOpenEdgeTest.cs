// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../EFCore-LICENSE.txt.
// Defaults adapted from dotnet/efcore v11.0.1, test/EFCore.Sqlite.FunctionalTests/StoreGeneratedSqliteTest.cs.

using System;
using EFCore.OpenEdge.SpecificationTests.Fixtures;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core StoreGenerated specifications on OpenEdge.</summary>
public sealed class StoreGeneratedOpenEdgeTest(OpenEdgeStoreGeneratedFixture fixture)
    : StoreGeneratedTestBase<OpenEdgeStoreGeneratedFixture>(fixture)
{
    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => OpenEdgeTestHelpers.EnlistContext(facade, transaction);

    // The upstream entity types are protected members of this test base.
    internal static void ConfigureStoreGeneration(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Gumball>(b =>
        {
            b.Property(e => e.Identity).HasDefaultValue("Banana Joe");
            b.Property(e => e.IdentityReadOnlyBeforeSave).HasDefaultValue("Doughnut Sheriff");
            b.Property(e => e.IdentityReadOnlyAfterSave).HasDefaultValue("Anton");
            b.Property(e => e.AlwaysIdentity).HasDefaultValue("Banana Joe");
            b.Property(e => e.AlwaysIdentityReadOnlyBeforeSave).HasDefaultValue("Doughnut Sheriff");
            b.Property(e => e.AlwaysIdentityReadOnlyAfterSave).HasDefaultValue("Anton");
            b.Property(e => e.Computed).HasDefaultValue("Alan");
            b.Property(e => e.ComputedReadOnlyBeforeSave).HasDefaultValue("Carmen");
            b.Property(e => e.ComputedReadOnlyAfterSave).HasDefaultValue("Tina Rex");
            b.Property(e => e.AlwaysComputed).HasDefaultValue("Alan");
            b.Property(e => e.AlwaysComputedReadOnlyBeforeSave).HasDefaultValue("Carmen");
            b.Property(e => e.AlwaysComputedReadOnlyAfterSave).HasDefaultValue("Tina Rex");
        });

        // The base model covers every combination of before/after-save behavior. Only generated
        // strings have a database default, including properties generated exclusively on update.
        EntityTypeBuilder<Anais> anais = modelBuilder.Entity<Anais>();
        foreach (IMutableProperty property in anais.Metadata.GetDeclaredProperties())
        {
            if (property.ClrType == typeof(string) && property.ValueGenerated != ValueGenerated.Never)
            {
                property.SetDefaultValue("Rabbit");
            }
        }

        modelBuilder.Entity<NonStoreGenDependent>().Property(e => e.HasTemp).HasDefaultValue(777);
        ConfigureBackingFieldDefaults(modelBuilder);
        ConfigureSequenceKeys(modelBuilder);
    }

    private static void ConfigureBackingFieldDefaults(ModelBuilder modelBuilder)
    {
        // These properties are read back after insert through different field access modes.
        modelBuilder.Entity<WithBackingFields>(b =>
        {
            b.Property(e => e.NullableAsNonNullable).HasDefaultValue(1);
            b.Property(e => e.NonNullableAsNullable).HasDefaultValue(1);
        });

        modelBuilder.Entity<WithNoBackingFields>(b =>
        {
            b.Property(e => e.TrueDefault).HasDefaultValue(true).HasSentinel(true);
            b.Property(e => e.NonZeroDefault).HasDefaultValue(-1);
            b.Property(e => e.FalseDefault).HasDefaultValue(false);
            b.Property(e => e.ZeroDefault).HasDefaultValue(0);
        });

        modelBuilder.Entity<WithNullableBackingFields>(b =>
        {
            b.Property(e => e.NullableBackedBoolTrueDefault).HasDefaultValue(true);
            b.Property(e => e.NullableBackedIntNonZeroDefault).HasDefaultValue(-1);
            b.Property(e => e.NullableBackedBoolFalseDefault).HasDefaultValue(false);
            b.Property(e => e.NullableBackedIntZeroDefault).HasDefaultValue(0);
        });

        modelBuilder.Entity<WithObjectBackingFields>(b =>
        {
            b.Property(e => e.NullableBackedBoolTrueDefault).HasDefaultValue(true);
            b.Property(e => e.NullableBackedIntNonZeroDefault).HasDefaultValue(-1);
            b.Property(e => e.NullableBackedBoolFalseDefault).HasDefaultValue(false);
            b.Property(e => e.NullableBackedIntZeroDefault).HasDefaultValue(0);
        });
    }

    private static void ConfigureSequenceKeys(ModelBuilder modelBuilder)
    {
        string owner = modelBuilder.Model.GetDefaultSchema()
            ?? throw new InvalidOperationException("The store-generated fixture requires an isolated schema.");
        // Each table gets an independent sequence tracked by the schema's cleanup routine.
        // These relationships need temporary tracking keys until the graph is saved.
        PropertyBuilder<int> product = modelBuilder.Entity<OptionalProduct>().Property(e => e.Id);
        PropertyBuilder<int> category = modelBuilder.Entity<OptionalCategory>().Property(e => e.Id);
        PropertyBuilder<int> principal = modelBuilder.Entity<StoreGenPrincipal>().Property(e => e.Id);
        ConfigureDeferredKey(modelBuilder, product, owner + "_PROD");
        ConfigureDeferredKey(modelBuilder, category, owner + "_CAT");
        ConfigureDeferredKey(modelBuilder, principal, owner + "_GEN");

        // The principal's primary key also participates in a composite foreign key.
        PropertyBuilder<int> key = modelBuilder.Entity<CompositePrincipal>().Property(e => e.Id);
        ConfigureDeferredKey(modelBuilder, key, owner + "_KEY");

        // The remaining numeric keys wrap integers in an enum, class, struct or record. Reuse
        // the provider's sequence generator with each property's existing EF converter.
        Func<IProperty, ITypeBase, ValueGenerator> generate = key.Metadata.GetValueGeneratorFactory()
            ?? throw new InvalidOperationException("No OpenEdge sequence generator is configured.");
        foreach (IMutableEntityType entity in modelBuilder.Model.GetEntityTypes())
        {
            IMutableKey? primaryKey = entity.FindPrimaryKey();
            if (primaryKey == null || primaryKey.Properties.Count != 1)
            {
                continue;
            }

            IMutableProperty property = primaryKey.Properties[0];
            if (property.ValueGenerated != ValueGenerated.OnAdd || property.GetValueGeneratorFactory() != null
                || property.ClrType.IsPrimitive
                || (property.ClrType != typeof(KeyEnum) && property.GetValueConverter()?.ProviderClrType != typeof(int)))
            {
                continue;
            }

            property.SetValueGeneratorFactory((convertedKey, type) =>
            {
                ValueConverter converter = convertedKey.GetTypeMapping().Converter
                    ?? throw new InvalidOperationException("An integer key converter is required.");
                ValueGenerator generator = generate(convertedKey, type);
                return generator.WithConverter(converter);
            });
        }
    }

    private static void ConfigureDeferredKey(ModelBuilder modelBuilder, PropertyBuilder<int> key, string sequence)
    {
        modelBuilder.HasSequence<int>(sequence, "PUB");
        key.UseOpenEdgeSequenceOnSave(sequence, "PUB");
    }
}
