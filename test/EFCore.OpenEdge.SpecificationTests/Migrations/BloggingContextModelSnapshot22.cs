// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../EFCore-LICENSE.txt.
// Adapted from dotnet/efcore v11.0.1, test/EFCore.Sqlite.FunctionalTests/Migrations/MigrationsInfrastructureSqliteTest.cs.

using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>The EF 2.2 blogging snapshot with the OpenEdge schema and identifier limit.</summary>
internal sealed class BloggingContextModelSnapshot22 : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDefaultSchema("pub")
            .HasAnnotation("Relational:MaxIdentifierLength", 32)
            .HasAnnotation("ProductVersion", "2.2.4-servicing-10062");

        modelBuilder.Entity(
            "ModelSnapshot22.Blog", b =>
            {
                b.Property<int>("Id")
                    .ValueGeneratedOnAdd();

                b.Property<string>("Name");

                b.HasKey("Id");

                b.ToTable("Blogs");
            });

        modelBuilder.Entity(
            "ModelSnapshot22.Post", b =>
            {
                b.Property<int>("Id")
                    .ValueGeneratedOnAdd();

                b.Property<int?>("BlogId");

                b.Property<string>("Content");

                b.Property<DateTime>("EditDate");

                b.Property<string>("Title");

                b.HasKey("Id");

                b.HasIndex("BlogId");

                b.ToTable("Post");
            });

        modelBuilder.Entity(
            "ModelSnapshot22.Post", b => b.HasOne("ModelSnapshot22.Blog", "Blog")
                .WithMany("Posts")
                .HasForeignKey("BlogId"));
    }
}
