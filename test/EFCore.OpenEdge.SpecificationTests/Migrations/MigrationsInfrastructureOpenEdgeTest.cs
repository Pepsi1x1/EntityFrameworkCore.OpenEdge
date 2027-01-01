using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Exercises the EF migration pipeline and compares historical snapshots with OpenEdge models.</summary>
public sealed class MigrationsInfrastructureOpenEdgeTest(OpenEdgeMigrationsInfrastructureFixture fixture)
    : MigrationsInfrastructureTestBase<OpenEdgeMigrationsInfrastructureFixture>(fixture)
{
    /// <inheritdoc />
    public override void Can_get_active_provider()
    {
        base.Can_get_active_provider();
        Assert.Equal("EntityFrameworkCore.OpenEdge", base.ActiveProvider);
    }

    /// <inheritdoc />
    public override void Can_diff_against_2_2_model()
    {
        DbContextOptions<BloggingContext> options = this.CreateOptions<BloggingContext>();
        using BloggingContext context = new BloggingContext(options);
        BloggingContextModelSnapshot22 snapshot = new BloggingContextModelSnapshot22();
        base.DiffSnapshot(snapshot, context);
    }

    /// <inheritdoc />
    public override void Can_diff_against_2_1_ASP_NET_Identity_model()
        => this.DiffIdentitySnapshot(new AspNetIdentity2ModelSnapshot("2.1.0"));

    /// <inheritdoc />
    public override void Can_diff_against_2_2_ASP_NET_Identity_model()
        => this.DiffIdentitySnapshot(new AspNetIdentity2ModelSnapshot("2.2.0-preview1"));

    /// <inheritdoc />
    public override void Can_diff_against_3_0_ASP_NET_Identity_model()
        => this.DiffIdentitySnapshot(new AspNetIdentity30ModelSnapshot());

    private void DiffIdentitySnapshot(ModelSnapshot snapshot)
    {
        DbContextOptions<IdentityMigrationContext> options = this.CreateOptions<IdentityMigrationContext>();
        using IdentityMigrationContext context = new IdentityMigrationContext(options);
        base.DiffSnapshot(snapshot, context);
    }

    private DbContextOptions<TContext> CreateOptions<TContext>() where TContext : DbContext
    {
        // The snapshots describe the provider defaults, independent of the fixture's isolated owner and sequences.
        DbContextOptionsBuilder<TContext> builder = new DbContextOptionsBuilder<TContext>();
        return builder.UseOpenEdge(base.Fixture.TestStore.ConnectionString).Options;
    }

    protected override async Task ExecuteSqlAsync(string value)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using DbContext context = base.Fixture.CreateContext();
        await context.Database.OpenConnectionAsync(cancellationToken);
        ISqlGenerationHelper sql = context.GetService<ISqlGenerationHelper>();
        string[] batches = value.Split(sql.BatchTerminator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        foreach (string batch in batches)
        {
            if (!batch.StartsWith(sql.StartTransactionStatement, StringComparison.Ordinal))
            {
                await context.Database.ExecuteSqlRawAsync(batch, cancellationToken);
                continue;
            }

            // The OpenEdge script requests manual commit. ODBC requires a real transaction on the same connection.
            Assert.EndsWith(sql.CommitTransactionStatement, batch, StringComparison.Ordinal);
            string body = batch[sql.StartTransactionStatement.Length..^sql.CommitTransactionStatement.Length].Trim();
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await ExecuteMigrationAsync(context, body, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
    }

    private static async Task ExecuteMigrationAsync(DbContext context, string body, CancellationToken cancellationToken)
    {
        // These migrations emit at most one DDL command followed by a history insert or delete.
        // EF separates commands inside a transaction with newlines instead of batch terminators.
        int history = body.IndexOf("\nINSERT INTO ", StringComparison.Ordinal);
        if (history < 0)
        {
            history = body.IndexOf("\nDELETE FROM ", StringComparison.Ordinal);
        }

        if (history >= 0)
        {
            string ddl = body[..history].TrimEnd();
            await context.Database.ExecuteSqlRawAsync(ddl, cancellationToken);
            body = body[(history + 1)..];
        }

        await context.Database.ExecuteSqlRawAsync(body, cancellationToken);
    }
}
