using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Uses the standard library model for materialization interceptors.</summary>
public sealed class OpenEdgeLibraryContext(DbContextOptions options)
    : SingletonInterceptorsTestBase<OpenEdgeLibraryContext>.LibraryContext(options);
