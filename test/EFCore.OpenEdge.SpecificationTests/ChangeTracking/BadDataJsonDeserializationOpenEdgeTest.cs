using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core BadDataJsonDeserialization specifications on OpenEdge.</summary>
public sealed class BadDataJsonDeserializationOpenEdgeTest : BadDataJsonDeserializationTestBase
{
    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        OpenEdgeTestHelpers.Instance.UseProviderOptions(optionsBuilder);
        base.OnConfiguring(optionsBuilder);
    }
}
