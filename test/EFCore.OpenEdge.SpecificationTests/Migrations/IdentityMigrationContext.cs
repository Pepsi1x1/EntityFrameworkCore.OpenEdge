// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license. See ../EFCore-LICENSE.txt.
// Adapted from dotnet/efcore v11.0.1, test/EFCore.Sqlite.FunctionalTests/Migrations/MigrationsInfrastructureSqliteTest.cs.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestModels.AspNetIdentity;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Builds the EF specification suite's Identity model with current OpenEdge conventions.</summary>
internal sealed class IdentityMigrationContext(DbContextOptions<IdentityMigrationContext> options) : IdentityDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<IdentityUser>(b =>
        {
            b.HasIndex(u => u.NormalizedUserName).HasDatabaseName("UserNameIndex").IsUnique();
            b.HasIndex(u => u.NormalizedEmail).HasDatabaseName("EmailIndex");
            b.ToTable("AspNetUsers");
        });

        builder.Entity<IdentityUserClaim<string>>(b => b.ToTable("AspNetUserClaims"));

        builder.Entity<IdentityUserLogin<string>>(b => b.ToTable("AspNetUserLogins"));

        builder.Entity<IdentityUserToken<string>>(b => b.ToTable("AspNetUserTokens"));

        builder.Entity<IdentityRole>(b =>
        {
            b.HasIndex(r => r.NormalizedName).HasDatabaseName("RoleNameIndex").IsUnique();
            b.ToTable("AspNetRoles");
        });

        builder.Entity<IdentityRoleClaim<string>>(b => b.ToTable("AspNetRoleClaims"));

        builder.Entity<IdentityUserRole<string>>(b => b.ToTable("AspNetUserRoles"));

        builder.Entity<IdentityRole>(b =>
        {
            b.Property(e => e.ConcurrencyStamp).IsRequired(false);
            b.Property(e => e.Name).IsRequired(false);
            b.Property(e => e.NormalizedName).IsRequired(false);
        });

        builder.Entity<IdentityRoleClaim<string>>(b =>
        {
            b.Property(e => e.ClaimType).IsRequired(false);
            b.Property(e => e.ClaimValue).IsRequired(false);
        });

        builder.Entity<IdentityUser>(b =>
        {
            b.Property(e => e.ConcurrencyStamp).IsRequired(false);
            b.Property(e => e.Email).IsRequired(false);
            b.Property(e => e.NormalizedEmail).IsRequired(false);
            b.Property(e => e.NormalizedUserName).IsRequired(false);
            b.Property(e => e.PasswordHash).IsRequired(false);
            b.Property(e => e.PhoneNumber).IsRequired(false);
            b.Property(e => e.SecurityStamp).IsRequired(false);
            b.Property(e => e.UserName).IsRequired(false);
        });

        builder.Entity<IdentityUserClaim<string>>(b =>
        {
            b.Property(e => e.ClaimType).IsRequired(false);
            b.Property(e => e.ClaimValue).IsRequired(false);
        });

        builder.Entity<IdentityUserLogin<string>>()
            .Property(e => e.ProviderDisplayName)
            .IsRequired(false);

        builder.Entity<IdentityUserToken<string>>()
            .Property(e => e.Value)
            .IsRequired(false);
    }
}
