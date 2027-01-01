using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks the ODBC parameter types and positions of conditional membership operands.</summary>
public sealed class OpenEdgeCaseParameterTests
{
    /// <summary>The CASE result needs a store type even when its two branches share a parameter.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TypesBothGuidResultsAndPreservesTheBindings(bool reuse)
    {
        using MembershipContext context = CreateContext();
        Guid first = Guid.Parse("ed647ca1-4001-45e6-9c86-8d5ae8758ca8");
        Guid second = Guid.Parse("ff9ea775-9286-4528-8310-a805557a6916");
        List<Guid> keys = [first, second];
        List<Rank> ranks = [Rank.Junior];
        IQueryable<Member> query = reuse
            ? context.Set<Member>().Where(row => keys.Contains(ranks.Contains(row.Rank) ? first : first))
            : context.Set<Member>().Where(row => keys.Contains(ranks.Contains(row.Rank) ? first : second));

        using DbCommand command = query.CreateDbCommand();
        Assert.Contains("\"Rank\" = ? THEN CAST(? AS varchar(36))", command.CommandText);
        Assert.Contains("ELSE CAST(? AS varchar(36))", command.CommandText);
        Assert.Contains("END IN (?, ?)", command.CommandText);
        Assert.DoesNotContain(first.ToString(), command.CommandText);
        Assert.Equal(first.ToString(), command.Parameters[1].Value);
        Assert.Equal((reuse ? first : second).ToString(), command.Parameters[2].Value);
    }

    /// <summary>Boolean projections in a UNION ALL return integer values to the outer IN predicate.</summary>
    [Fact]
    public void TypesTheBooleanListWhenFilteringAUnion()
    {
        using MembershipContext context = CreateContext();
        bool[] flags = [false, true];
        IQueryable<bool> states = context.Set<Member>().Select(row => row.Enabled);
        using DbCommand command = states.Concat(states).Where(enabled => flags.Contains(enabled)).CreateDbCommand();

        Assert.Contains("UNION ALL", command.CommandText);
        Assert.Contains("IN (CAST(? AS integer), CAST(? AS integer))", command.CommandText);
        Assert.False(Assert.IsType<bool>(command.Parameters[0].Value));
        Assert.True(Assert.IsType<bool>(command.Parameters[1].Value));
    }

    /// <summary>An explicitly constant list still uses ordinary integer literals.</summary>
    [Fact]
    public void LeavesConstantBooleanValuesAlone()
    {
        using MembershipContext context = CreateContext();
        bool[] flags = [false, true];
        string sql = context.Set<Member>().Where(row => EF.Constant(flags).Contains(row.Enabled)).ToQueryString();

        Assert.Contains("IN (0, 1)", sql);
    }

    private static MembershipContext CreateContext()
    {
        DbContextOptions<MembershipContext> options = new DbContextOptionsBuilder<MembershipContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new MembershipContext(options);
    }

    private sealed class MembershipContext(DbContextOptions<MembershipContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Member>();
    }

    private sealed class Member
    {
        public int Id { get; set; }
        public Rank Rank { get; set; }
        public bool Enabled { get; set; }
    }

    private enum Rank
    {
        None,
        Junior
    }
}
