using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks how membership queries compare concrete column sets.</summary>
public sealed class OpenEdgeUnionPredicateTests
{
    /// <summary>Every row belongs to the unfiltered projection, including two matching null values.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesNegatedMembership(bool nullable)
    {
        DbContextOptions<RatingContext> options = new DbContextOptionsBuilder<RatingContext>()
            .UseOpenEdge("DSN=Offline").Options;
        using RatingContext context = new RatingContext(options);
        IQueryable<Rating> all = context.Set<Rating>();
        IQueryable<Rating> filters = nullable
            ? all.Where(row => !all.Select(other => other.OptionalScore).Contains(row.OptionalScore))
            : all.Where(row => !all.Select(other => other.Score).Contains(row.Score));
        string sql = filters.Select(row => row.Id).ToQueryString();

        Assert.DoesNotContain("NOT IN", sql);
        Assert.DoesNotContain("NOT EXISTS", sql);
        Assert.Contains("WHERE 1 = 0", sql);
    }

    /// <summary>A filtered or incomplete lookup cannot guarantee membership.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KeepsRestrictedMembership(bool restrictedByType)
    {
        DbContextOptions<RatingContext> options = new DbContextOptionsBuilder<RatingContext>()
            .UseOpenEdge("DSN=Offline").Options;
        using RatingContext context = new RatingContext(options);
        IQueryable<Rating> all = context.Set<Rating>();
        IQueryable<Rating> subset = restrictedByType ? context.Set<Review>() : all.Where(other => other.Id > 2);
        string sql = all.Where(row => !subset.Select(other => other.Score).Contains(row.Score))
            .Select(row => row.Id).ToQueryString();

        Assert.Contains("NOT IN", sql);
        Assert.DoesNotContain("WHERE 1 = 0", sql);
    }

    private sealed class RatingContext(DbContextOptions<RatingContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Rating>().UseTpcMappingStrategy();
            modelBuilder.Entity<Rating>().Property(value => value.Id).ValueGeneratedNever();
            modelBuilder.Entity<Review>().ToTable("Reviews");
            modelBuilder.Entity<Vote>().ToTable("Votes");
        }
    }

    private abstract class Rating
    {
        public int Id { get; set; }
        public byte Score { get; set; }
        public byte? OptionalScore { get; set; }
    }

    private sealed class Review : Rating;
    private sealed class Vote : Rating;
}
