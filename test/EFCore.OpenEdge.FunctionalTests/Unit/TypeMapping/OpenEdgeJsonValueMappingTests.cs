using System;
using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.TypeMapping;

/// <summary>Checks the JSON and relational representations supplied by the provider's type mappings.</summary>
public sealed class OpenEdgeJsonValueMappingTests
{
    /// <summary>JSON retains the clock's full precision even though ODBC binds a TimeSpan.</summary>
    [Theory]
    [InlineData("00:00:00.0000000")]
    [InlineData("01:02:03.0040050")]
    [InlineData("23:59:59.9999999")]
    public void TimeOnlyUsesRoundTripJsonAndTimeSpanBinding(string clock)
    {
        using DbContext context = CreateContext();
        IRelationalTypeMappingSource mappings = context.GetService<IRelationalTypeMappingSource>();
        RelationalTypeMapping mapping = mappings.GetMapping(typeof(TimeOnly));
        TimeOnly value = TimeOnly.Parse(clock, CultureInfo.InvariantCulture);
        JsonValueReaderWriter readerWriter = mapping.JsonValueReaderWriter;

        string json = readerWriter.ToJsonString(value);
        object restored = readerWriter.FromJsonString(json);
        object providerValue = mapping.Converter.ConvertToProvider(value);

        Assert.Equal($"\"{clock}\"", json);
        Assert.Equal(value, restored);
        Assert.Equal(DbType.Time, mapping.DbType);
        Assert.Equal(value.ToTimeSpan(), providerValue);
    }

    /// <summary>Every bit of an unsigned enum survives both signed JSON and unsigned SQL storage.</summary>
    [Fact]
    public void UnsignedEnumRetainsItsFullRangeAcrossBothFormats()
    {
        using DbContext context = CreateContext();
        IRelationalTypeMappingSource mappings = context.GetService<IRelationalTypeMappingSource>();
        RelationalTypeMapping mapping = mappings.GetMapping(typeof(Bits));
        JsonValueReaderWriter readerWriter = mapping.JsonValueReaderWriter;
        Assert.Equal("decimal(20,0)", mapping.StoreType);

        foreach ((Bits value, string expectedJson) in new[]
        {
            (Bits.None, "0"),
            (Bits.LowBits, "9223372036854775807"),
            (Bits.HighBit, "-9223372036854775808"),
            (Bits.All, "-1")
        })
        {
            string json = readerWriter.ToJsonString(value);
            object fromJson = readerWriter.FromJsonString(json);
            object stored = mapping.Converter.ConvertToProvider(value);
            object fromStore = mapping.Converter.ConvertFromProvider(stored);

            Assert.Equal(expectedJson, json);
            Assert.Equal(value, fromJson);
            Assert.Equal((decimal)(ulong)value, stored);
            Assert.Equal(value, fromStore);
        }

        Assert.Throws<OverflowException>(() => mapping.Converter.ConvertFromProvider(-1m));
        Assert.Throws<OverflowException>(() => mapping.Converter.ConvertFromProvider(ulong.MaxValue + 1m));
    }

    /// <summary>Ordinary unsigned integers retain unsigned JSON numbers and SQL parameter values.</summary>
    [Fact]
    public void UnsignedIntegerRemainsUnsignedInJsonAndSql()
    {
        using DbContext context = CreateContext();
        IRelationalTypeMappingSource mappings = context.GetService<IRelationalTypeMappingSource>();
        RelationalTypeMapping mapping = mappings.GetMapping(typeof(ulong));

        string json = mapping.JsonValueReaderWriter.ToJsonString(ulong.MaxValue);
        object stored = mapping.Converter.ConvertToProvider(ulong.MaxValue);

        Assert.Equal("18446744073709551615", json);
        Assert.Equal((decimal)ulong.MaxValue, stored);
    }

    /// <summary>Element metadata distinguishes a primitive byte collection from a scalar binary value.</summary>
    [Fact]
    public void ByteCollectionUsesJsonArrayWhileBinaryUsesBase64()
    {
        using DbContext context = CreateContext();
        IRelationalTypeMappingSource mappings = context.GetService<IRelationalTypeMappingSource>();
        RelationalTypeMapping binary = mappings.GetMapping(typeof(byte[]));
        RelationalTypeMapping element = mappings.GetMapping(typeof(byte));
        RelationalTypeMapping collection = mappings.FindMapping(typeof(byte[]), context.Model, element);
        byte[] bytes = [1, 2, 3];

        string base64 = binary.JsonValueReaderWriter.ToJsonString(bytes);
        string array = collection.JsonValueReaderWriter.ToJsonString(bytes);
        object restored = collection.JsonValueReaderWriter.FromJsonString(array);

        Assert.Equal(DbType.Binary, binary.DbType);
        Assert.Equal("\"AQID\"", base64);
        Assert.Equal("[1,2,3]", array);
        byte[] elements = Assert.IsType<byte[]>(restored);
        Assert.Equal(bytes, elements);
    }

    private static DbContext CreateContext()
    {
        DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge("DSN=JsonMappingTests", "PUB").Options;
        return new DbContext(options);
    }

    private enum Bits : ulong
    {
        None = 0,
        LowBits = long.MaxValue,
        HighBit = 1UL << 63,
        All = ulong.MaxValue
    }
}
