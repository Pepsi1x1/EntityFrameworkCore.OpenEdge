#nullable enable

using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Checks partitioned paging across joins without opening an ODBC connection.</summary>
    public sealed class OpenEdgeJoinedPagingTests
    {
        /// <summary>Each book ranks its own matching authors, in the requested descending order.</summary>
        [Fact]
        public void FilteredManyToManyIncludeRebindsBothSidesOfTheJoin()
        {
            using LibraryContext context = CreateContext();
            string sql = context.Set<Book>()
                .Include(book => book.Authors.Where(author => author.Id > 2)
                    .OrderByDescending(author => author.Id).Skip(1).Take(2))
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Contains("SELECT COUNT(*) FROM", sql);
            Assert.Matches("ON \"oe_rank_\\w+\"[.]\"AuthorsId\" = \"oe_rank_\\w+\"[.]\"Id\"", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"BooksId\" = \"\\w+\"[.]\"BooksId\"", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" > 2", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" >= \"\\w+\"[.]\"Id\"", sql);
        }

        /// <summary>Nonunique sort values must not assign several joined rows the same position.</summary>
        [Fact]
        public void ManyToManyOrderingUsesTheJoinKeyToBreakTies()
        {
            using LibraryContext context = CreateContext();
            string sql = context.Set<Book>()
                .SelectMany(book => book.Authors.OrderBy(author => author.Rating).Take(1))
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Contains("SELECT COUNT(*) FROM", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Rating\" < \"\\w+\"[.]\"Rating\"", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Rating\" = \"\\w+\"[.]\"Rating\"", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"AuthorsId\" (?:<|<=) \"\\w+\"[.]\"AuthorsId\"", sql);
        }

        /// <summary>An optional reference in a grouped projection must remain a left join in the count.</summary>
        [Fact]
        public void FirstInGroupRetainsOptionalReference()
        {
            using LibraryContext context = CreateContext();
            string sql = context.Set<Book>()
                .Include(book => book.Editor)
                .GroupBy(book => book.Id)
                .Select(group => group.First())
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Contains("SELECT COUNT(*) FROM", sql);
            Assert.Matches("LEFT JOIN [^\\r\\n]+ AS \"oe_rank_\\w+\" ON \"oe_rank_\\w+\"[.]\"EditorId\" = \"oe_rank_\\w+\"[.]\"Id\"", sql);
        }

        private static LibraryContext CreateContext()
        {
            DbContextOptions<LibraryContext> options = new DbContextOptionsBuilder<LibraryContext>()
                .UseOpenEdge("DSN=Offline")
                .Options;
            return new LibraryContext(options);
        }

        private sealed class LibraryContext(DbContextOptions<LibraryContext> options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Book>().HasMany(book => book.Authors)
                    .WithMany(author => author.Books).UsingEntity("BookAuthors");
                modelBuilder.Entity<Book>().HasOne(book => book.Editor)
                    .WithMany().HasForeignKey(book => book.EditorId);
            }
        }

        private sealed class Book
        {
            public int Id { get; set; }
            public List<Author> Authors { get; set; } = new List<Author>();
            public int? EditorId { get; set; }
            public Author? Editor { get; set; }
        }

        private sealed class Author
        {
            public int Id { get; set; }
            public int Rating { get; set; }
            public List<Book> Books { get; set; } = new List<Book>();
        }
    }
}
