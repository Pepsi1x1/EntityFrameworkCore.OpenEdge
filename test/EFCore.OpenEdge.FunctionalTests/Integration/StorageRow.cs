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
    }
}
