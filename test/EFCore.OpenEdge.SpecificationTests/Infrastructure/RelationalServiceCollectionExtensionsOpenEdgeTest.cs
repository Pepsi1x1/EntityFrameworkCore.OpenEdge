using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Checks EF's relational services and their lifetimes.</summary>
public sealed class RelationalServiceCollectionExtensionsOpenEdgeTest()
    : RelationalServiceCollectionExtensionsTestBase(OpenEdgeTestHelpers.Instance);
