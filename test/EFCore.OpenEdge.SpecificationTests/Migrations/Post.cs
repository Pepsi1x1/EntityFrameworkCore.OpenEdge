// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../EFCore-LICENSE.txt.
// Adapted from dotnet/efcore v11.0.1, test/EFCore.Sqlite.FunctionalTests/Migrations/MigrationsInfrastructureSqliteTest.cs.

using System;

namespace ModelSnapshot22;

/// <summary>The optional dependent in the original EF 2.2 blogging model.</summary>
internal sealed class Post
{
    public int Id { get; set; }
    public string? Title { get; set; }
    public string? Content { get; set; }
    public DateTime EditDate { get; set; }
    public Blog? Blog { get; set; }
}
