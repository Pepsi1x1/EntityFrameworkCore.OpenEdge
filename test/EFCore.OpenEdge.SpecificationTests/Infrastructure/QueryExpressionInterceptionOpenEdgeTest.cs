using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Exercises queryexpression interception on the OpenEdge provider.</summary>
public sealed class QueryExpressionInterceptionOpenEdgeTest(OpenEdgeInterceptionFixture fixture)
    : QueryExpressionInterceptionTestBase(fixture), IClassFixture<OpenEdgeInterceptionFixture>;
