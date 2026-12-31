using System;

namespace EFCore.OpenEdge.FunctionalTests.Integration
{
    /// <summary>Representative CLR values that need OpenEdge-specific mappings.</summary>
    public sealed class StorageRow
    {
        public Guid Id { get; set; }
        public DateTime TimestampValue { get; set; }
        public DateTimeOffset ZonedValue { get; set; }
        public DateOnly DayValue { get; set; }
        public TimeOnly ClockValue { get; set; }
        public decimal Amount { get; set; }
        public byte[] Bytes { get; set; }
        public string Label { get; set; }
        public bool Enabled { get; set; }
        public long LargeInteger { get; set; }
        public short SmallInteger { get; set; }
        public sbyte TinyInteger { get; set; }
        public byte UnsignedByte { get; set; }
        public double DoubleValue { get; set; }
        public float SingleValue { get; set; }
        public TimeSpan TimeValue { get; set; }
        public bool? OptionalBit { get; set; }
        public byte[] BlobValue { get; set; }
        public string ClobValue { get; set; }
    }
}
