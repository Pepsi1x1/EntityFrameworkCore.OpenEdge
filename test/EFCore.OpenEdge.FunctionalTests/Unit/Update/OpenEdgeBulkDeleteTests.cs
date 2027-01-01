using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update;

/// <summary>Verifies captured-key deletes through EF's real query and command pipeline with an offline connection.</summary>
public sealed class OpenEdgeBulkDeleteTests
{
    /// <summary>The predicate is checked again under lock before any writes and only principal rows contribute to the result.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CapturesKeysBeforeDeletingInForeignKeyOrderAsync(bool asynchronous)
    {
        using BulkDeleteConnection connection = new BulkDeleteConnection(2);
        using BulkDeleteContext context = new BulkDeleteContext(connection);
        int threshold = 42;
        int affected = asynchronous
            ? await context.Parents.Where(parent => EF.Property<int>(parent, "Id") > threshold).ExecuteDeleteAsync()
            : context.Parents.Where(parent => EF.Property<int>(parent, "Id") > threshold).ExecuteDelete();

        Assert.Equal(2, affected);
        Assert.True(connection.Committed);
        Assert.False(connection.RolledBack);
        Assert.Collection(connection.Commands,
            capture =>
            {
                Assert.StartsWith("SELECT \"Id\" FROM \"PUB\".\"Parents\"", capture.Sql);
                Assert.DoesNotContain("FOR UPDATE", capture.Sql);
                Assert.Equal([42], capture.Parameters);
            },
            locked =>
            {
                Assert.EndsWith("WHERE \"Parents\".\"Id\" IN (?, ?) FOR UPDATE", locked.Sql);
                Assert.Equal([100, 101], locked.Parameters);
            },
            verified =>
            {
                Assert.Equal(connection.Commands[0].Sql, verified.Sql);
                Assert.Equal([42], verified.Parameters);
            },
            note => Assert.StartsWith("DELETE FROM \"PUB\".\"Notes\"", note.Sql),
            child => Assert.StartsWith("DELETE FROM \"PUB\".\"Children\"", child.Sql),
            parent => Assert.StartsWith("DELETE FROM \"PUB\".\"Parents\"", parent.Sql));
        foreach ((string sql, object[] parameters) in connection.Commands.Skip(3))
        {
            Assert.Contains("\"Parents\".\"Id\" IN (?, ?)", sql);
            Assert.Equal([100, 101], parameters);
        }
    }

    /// <summary>A changed ID with an unchanged count must abort before the first mutation.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task RejectsChangedMembershipWhileLockingAsync(int changedAt)
    {
        using BulkDeleteConnection connection = new BulkDeleteConnection(2) { ChangeKeyOnCommand = changedAt };
        using BulkDeleteContext context = new BulkDeleteContext(connection);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => context.Parents.ExecuteDeleteAsync());
        Assert.Equal(changedAt, connection.Commands.Count);
        Assert.All(connection.Commands, command => Assert.StartsWith("SELECT", command.Sql));
        Assert.True(connection.RolledBack);
    }

    /// <summary>Selection limits fail before any write and never truncate the principal set.</summary>
    [Fact]
    public async Task RollsBackAnOversizedSelectionAsync()
    {
        using BulkDeleteConnection connection = new BulkDeleteConnection(257);
        using BulkDeleteContext context = new BulkDeleteContext(connection);
        await Assert.ThrowsAsync<InvalidOperationException>(() => context.Parents.ExecuteDeleteAsync());
        Assert.Single(connection.Commands);
        Assert.True(connection.RolledBack);
        Assert.False(connection.Committed);
    }

    /// <summary>An unexpected principal count rolls back the provider's transaction.</summary>
    [Fact]
    public void RollsBackOnPrincipalCountMismatch()
    {
        using BulkDeleteConnection connection = new BulkDeleteConnection(2) { AffectedRows = 1 };
        using BulkDeleteContext context = new BulkDeleteContext(connection);
        Assert.Throws<DbUpdateConcurrencyException>(() => context.Parents.ExecuteDelete());
        Assert.True(connection.RolledBack);
        Assert.False(connection.Committed);
    }

    /// <summary>The largest supported key set is bound in full on every dependent and principal delete.</summary>
    [Fact]
    public void BindsEveryCapturedKeyAtTheLimit()
    {
        using BulkDeleteConnection connection = new BulkDeleteConnection(256);
        using BulkDeleteContext context = new BulkDeleteContext(connection);
        Assert.Equal(256, context.Parents.ExecuteDelete());
        Assert.Equal(6, connection.Commands.Count);
        int[] expected = Enumerable.Range(100, 256).ToArray();
        foreach ((string _, object[] parameters) in connection.Commands.Skip(3))
        {
            Assert.Equal(expected, parameters.Cast<int>());
        }
    }

    /// <summary>Cancellation after the first dependent write must not cancel the rollback itself.</summary>
    [Fact]
    public async Task RollsBackAfterCancellationBetweenWritesAsync()
    {
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        using BulkDeleteConnection connection = new BulkDeleteConnection(1) { AfterWrite = cancellation.Cancel };
        using BulkDeleteContext context = new BulkDeleteContext(connection);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.Parents.ExecuteDeleteAsync(cancellation.Token));
        Assert.Equal(4, connection.Commands.Count);
        Assert.True(connection.RolledBack);
        Assert.False(connection.Committed);
    }

    /// <summary>An empty result issues no mutations and leaves a caller-owned transaction open.</summary>
    [Fact]
    public void RetainsTheExplicitTransactionAndClearsPooledPlans()
    {
        using BulkDeleteConnection connection = new BulkDeleteConnection(0);
        using BulkDeleteContext context = new BulkDeleteContext(connection);
        using IDbContextTransaction transaction = context.Database.BeginTransaction();
        Assert.Equal(0, context.Parents.ExecuteDelete());
        Assert.Single(connection.Commands);
        Assert.Equal(12, context.Children.ExecuteDelete());
        Assert.Equal("DELETE FROM \"PUB\".\"Children\"", connection.Commands[1].Sql);
        Assert.False(connection.Committed);
        Assert.False(connection.RolledBack);
        transaction.Rollback();
        Assert.True(connection.RolledBack);
    }

    /// <summary>Cancellation is observed before the provider starts the transaction.</summary>
    [Fact]
    public async Task HonorsCancellationBeforeCaptureAsync()
    {
        using BulkDeleteConnection connection = new BulkDeleteConnection(1);
        using BulkDeleteContext context = new BulkDeleteContext(connection);
        CancellationToken cancelled = new CancellationToken(canceled: true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.Parents.ExecuteDeleteAsync(cancelled));
        Assert.Empty(connection.Commands);
        Assert.False(connection.Committed);
    }

    /// <summary>Ambient transactions cannot protect the multi-statement operation.</summary>
    [Fact]
    public void RejectsAnAmbientTransactionBeforeReading()
    {
        using BulkDeleteConnection connection = new BulkDeleteConnection(1);
        using BulkDeleteContext context = new BulkDeleteContext(connection);
        using TransactionScope scope = new TransactionScope(TransactionScopeOption.RequiresNew);
        Assert.Throws<NotSupportedException>(() => context.Parents.ExecuteDelete());
        Assert.Empty(connection.Commands);
    }

    /// <summary>Dirty reads could select an uncommitted principal row.</summary>
    [Fact]
    public void RejectsReadUncommittedBeforeReading()
    {
        using BulkDeleteConnection connection = new BulkDeleteConnection(1);
        using BulkDeleteContext context = new BulkDeleteContext(connection);
        using IDbContextTransaction transaction = context.Database.BeginTransaction(System.Data.IsolationLevel.ReadUncommitted);
        Assert.Throws<NotSupportedException>(() => context.Parents.ExecuteDelete());
        Assert.Empty(connection.Commands);
        Assert.False(connection.RolledBack);
        transaction.Rollback();
    }
}
