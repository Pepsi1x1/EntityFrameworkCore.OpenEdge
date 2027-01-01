using Microsoft.EntityFrameworkCore.Types;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Runs the EF relational Decimal specifications against OpenEdge.</summary>
public sealed class DecimalTypeOpenEdgeTest(OpenEdgeDecimalTypeFixture fixture, ITestOutputHelper output)
    : RelationalTypeTestBase<decimal, OpenEdgeDecimalTypeFixture>(fixture, output);
