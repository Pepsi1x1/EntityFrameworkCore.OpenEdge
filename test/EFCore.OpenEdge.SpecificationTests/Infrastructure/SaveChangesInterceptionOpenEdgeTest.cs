using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Exercises savechanges interception on the OpenEdge provider.</summary>
public sealed class SaveChangesInterceptionOpenEdgeTest(OpenEdgeInterceptionFixture fixture)
    : SaveChangesInterceptionTestBase(fixture), IClassFixture<OpenEdgeInterceptionFixture>;
