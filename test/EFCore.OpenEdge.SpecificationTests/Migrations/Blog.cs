// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../EFCore-LICENSE.txt.
// Adapted from dotnet/efcore v11.0.1, test/EFCore.Sqlite.FunctionalTests/Migrations/MigrationsInfrastructureSqliteTest.cs.

using System.Collections.Generic;

namespace ModelSnapshot22;

/// <summary>The principal in the original EF 2.2 blogging model.</summary>
internal sealed class Blog
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public ICollection<Post> Posts { get; set; } = new List<Post>();
}
