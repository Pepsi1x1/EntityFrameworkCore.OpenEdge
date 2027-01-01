using System;
using System.Reflection;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using EntityFrameworkCore.OpenEdge.ValueGeneration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Scaffolding;

/// <summary>Checks the public entry points EF uses to reconstruct OpenEdge compiled models.</summary>
public sealed class OpenEdgeCompiledModelTests
{
    /// <summary>The default must belong to the concrete mapping and reproduce its runtime reader.</summary>
    [Theory]
    [InlineData(typeof(int), typeof(OpenEdgeIntTypeMapping))]
    [InlineData(typeof(bool), typeof(OpenEdgeBoolTypeMapping))]
    [InlineData(typeof(DateOnly), typeof(OpenEdgeDateOnlyTypeMapping))]
    [InlineData(typeof(DateTime), typeof(OpenEdgeTimestampTypeMapping))]
    [InlineData(typeof(DateTimeOffset), typeof(OpenEdgeTimestampTimezoneTypeMapping))]
    [InlineData(typeof(TimeSpan), typeof(OpenEdgeTimeTypeMapping))]
    [InlineData(typeof(byte[]), typeof(OpenEdgeBinaryTypeMapping))]
    [InlineData(typeof(JsonTypePlaceholder), typeof(OpenEdgeJsonTypeMapping))]
    public void ExposesConcreteDefaultMapping(Type clrType, Type mappingType)
    {
        using SequenceContext context = CreateContext();
        RelationalTypeMapping runtime = context.GetService<IRelationalTypeMappingSource>().GetMapping(clrType);
        PropertyInfo property = mappingType.GetProperty("Default", BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
        Assert.NotNull(property);
        Assert.False(property.CanWrite);
        Assert.Equal(mappingType, property.PropertyType);
        RelationalTypeMapping mapping = Assert.IsAssignableFrom<RelationalTypeMapping>(property.GetValue(null));
        Assert.Same(mapping, property.GetValue(null));
        Assert.Equal(runtime.GetType(), mapping.GetType());
        Assert.Equal(runtime.StoreType, mapping.StoreType);
        Assert.Equal(runtime.DbType, mapping.DbType);
        Assert.Equal(runtime.ClrType, mapping.ClrType);
        Assert.Equal(runtime.GetDataReaderMethod(), mapping.GetDataReaderMethod());
    }

    /// <summary>Factory instances consume the serialized metadata, including deferred timing.</summary>
    [Fact]
    public void RecreatesGeneratorsFromRuntimePropertyMetadata()
    {
        using SequenceContext context = CreateContext();
        IEntityType entity = context.Model.FindEntityType(typeof(Customer));
        IProperty key = entity.FindProperty(nameof(Customer.Id));
        IProperty code = entity.FindProperty(nameof(Customer.Code));
        Assert.IsType<OpenEdgeSequenceValueGeneratorFactory<int>>(key.GetValueGeneratorFactory().Target);
        Assert.IsType<OpenEdgeSequenceValueGeneratorFactory<long>>(code.GetValueGeneratorFactory().Target);
        ValueGenerator temporary = new OpenEdgeSequenceValueGeneratorFactory<int>().Create(key, entity);
        ValueGenerator permanent = new OpenEdgeSequenceValueGeneratorFactory<long>().Create(code, entity);
        Assert.True(temporary.GeneratesTemporaryValues);
        Assert.False(permanent.GeneratesTemporaryValues);
        Assert.Equal("customer_key", key["OpenEdge:SequenceName"]);
        Assert.Equal("PUB", key["OpenEdge:SequenceSchema"]);
        Assert.Equal("customer_code", code["OpenEdge:SequenceName"]);
        Assert.Null(code["OpenEdge:SequenceSchema"]);
    }

    /// <summary>Temporary sequence keys use the converted model type for change tracking.</summary>
    [Fact]
    public void ConvertsGeneratedNumbersToStronglyTypedKeys()
    {
        using SequenceContext context = CreateContext();
        var key = context.Add(new ConvertedCustomer()).Property(customer => customer.Id);
        Assert.True(key.IsTemporary);
        Assert.True(key.CurrentValue.Value < 0);
        Assert.IsType<OpenEdgeSequenceValueGeneratorFactory<int>>(key.Metadata.GetValueGeneratorFactory().Target);
    }

    /// <summary>A convention may assign an unset numeric generator but cannot replace an explicit sequence.</summary>
    [Fact]
    public void PreservesSequenceConfigurationPrecedence()
    {
        ModelBuilder builder = new ModelBuilder();
        var key = builder.Entity<Customer>().Property(customer => customer.Id);
        IConventionProperty metadata = (IConventionProperty)key.Metadata;
        Assert.NotNull(metadata.Builder.UseOpenEdgeSequence("initial", "PUB"));
        Assert.IsType<OpenEdgeSequenceValueGeneratorFactory<int>>(metadata.GetValueGeneratorFactory().Target);

        key.UseOpenEdgeSequenceOnSave("explicit_key", "owner");
        Assert.Null(metadata.Builder.UseOpenEdgeSequence("later", "PUB"));
        Assert.Equal("explicit_key", metadata["OpenEdge:SequenceName"]);
        Assert.Equal("owner", metadata["OpenEdge:SequenceSchema"]);
        Assert.Equal(true, metadata["OpenEdge:SequenceOnSave"]);
    }

    private static SequenceContext CreateContext()
    {
        DbContextOptions<SequenceContext> options = new DbContextOptionsBuilder<SequenceContext>()
            .UseOpenEdge("DSN=Offline", "PUB").Options;
        return new SequenceContext(options);
    }

    private sealed class SequenceContext(DbContextOptions<SequenceContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Customer>().Property(row => row.Id).UseOpenEdgeSequenceOnSave("customer_key", "PUB");
            modelBuilder.Entity<Customer>().Property(row => row.Code).UseOpenEdgeSequence("customer_code");
            var converted = modelBuilder.Entity<ConvertedCustomer>().Property(row => row.Id)
                .HasConversion(key => key.Value, value => new CustomerKey(value)).ValueGeneratedOnAdd();
            converted.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Throw);
            ((IConventionProperty)converted.Metadata).Builder.UseOpenEdgeSequence("converted_key", "PUB");
        }
    }

    private sealed class Customer
    {
        public int Id { get; set; }
        public long Code { get; set; }
    }

    private sealed class ConvertedCustomer
    {
        public CustomerKey Id { get; set; }
    }

    private readonly record struct CustomerKey(int Value);
}
