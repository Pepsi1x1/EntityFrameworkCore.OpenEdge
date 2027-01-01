using System;
using System.Collections.Generic;
using EntityFrameworkCore.OpenEdge.ValueGeneration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update;

/// <summary>Checks sequence metadata and deferred key conversion without opening a connection.</summary>
public sealed class OpenEdgeConvertedSequenceTests
{
    /// <summary>Each key sharing a sequence must generate a temporary value in its own model type.</summary>
    [Fact]
    public void SharedSequenceConvertsImplicitEnumAndWrappedIntegerKeys()
    {
        DbContextOptionsBuilder options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline");
        using DbContext conventions = new DbContext(options.Options);
        ModelBuilder builder = new ModelBuilder(ConventionSet.CreateConventionSet(conventions));
        builder.HasSequence<int>("Shared", "PUB");
        ConfigureKey<DayOfWeek>(builder, "Days");
        ConfigureKey<Tuple<int>>(builder, "Classes")
            .HasConversion(value => value.Item1, number => Tuple.Create(number));
        ConfigureKey<ValueTuple<int>>(builder, "Structs")
            .HasConversion(value => value.Item1, number => ValueTuple.Create(number));

        foreach (IMutableEntityType entity in builder.Model.GetEntityTypes())
        {
            IConventionProperty key = (IConventionProperty)entity.FindProperty("Id");
            Assert.NotNull(key.Builder.UseOpenEdgeSequenceOnSave("Shared", "PUB"));
        }

        using DbContext context = new DbContext(options.UseModel(builder.FinalizeModel()).Options);
        Assert.True((int)Add<DayOfWeek>(context, "Days") < 0);
        Assert.True(Add<Tuple<int>>(context, "Classes").Item1 < 0);
        Assert.True(Add<ValueTuple<int>>(context, "Structs").Item1 < 0);
    }

    /// <summary>An explicit text conversion takes precedence over the enum's numeric underlying type.</summary>
    [Fact]
    public void SkipsEnumsMappedAsStrings()
    {
        ModelBuilder builder = new ModelBuilder();
        PropertyBuilder<DayOfWeek> property = ConfigureKey<DayOfWeek>(builder, "Days").HasConversion<string>();
        IConventionProperty key = (IConventionProperty)property.Metadata;
        Assert.Null(key.Builder.UseOpenEdgeSequenceOnSave("Shared", "PUB"));
        Assert.Null(key.GetValueGeneratorFactory());
        Assert.Null(key["OpenEdge:SequenceName"]);
    }

    private static PropertyBuilder<TKey> ConfigureKey<TKey>(ModelBuilder builder, string name)
    {
        EntityTypeBuilder<Dictionary<string, object>> entity = builder.SharedTypeEntity<Dictionary<string, object>>(name);
        PropertyBuilder<TKey> key = entity.IndexerProperty<TKey>("Id").ValueGeneratedOnAdd();
        entity.HasKey("Id");
        return key;
    }

    private static TKey Add<TKey>(DbContext context, string name)
    {
        PropertyEntry key = context.Set<Dictionary<string, object>>(name).Add(new Dictionary<string, object>()).Property("Id");
        Assert.True(key.IsTemporary);
        Assert.Equal("Shared", key.Metadata["OpenEdge:SequenceName"]);
        Assert.Equal("PUB", key.Metadata["OpenEdge:SequenceSchema"]);
        Assert.Equal(true, key.Metadata["OpenEdge:SequenceOnSave"]);
        Assert.IsType<OpenEdgeSequenceValueGeneratorFactory<int>>(key.Metadata.GetValueGeneratorFactory().Target);
        return Assert.IsType<TKey>(key.CurrentValue);
    }
}
