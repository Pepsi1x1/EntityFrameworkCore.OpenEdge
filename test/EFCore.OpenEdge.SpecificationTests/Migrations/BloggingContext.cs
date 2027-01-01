// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../EFCore-LICENSE.txt.
// Adapted from dotnet/efcore v11.0.1, test/EFCore.Sqlite.FunctionalTests/Migrations/MigrationsInfrastructureSqliteTest.cs.

using Microsoft.EntityFrameworkCore;
using ModelSnapshot22;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Builds the blogging model with the current OpenEdge provider conventions.</summary>
internal sealed class BloggingContext(DbContextOptions<BloggingContext> options) : DbContext(options)
{
    public DbSet<Blog> Blogs => base.Set<Blog>();
}
