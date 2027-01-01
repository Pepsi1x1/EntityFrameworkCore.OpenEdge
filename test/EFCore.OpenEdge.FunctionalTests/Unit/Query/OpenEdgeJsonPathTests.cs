using System.Linq;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies the optional bounded JSON mapping in EF's SQL translation pipeline.</summary>
public sealed class OpenEdgeJsonPathTests
{
    /// <summary>EF model names determine the SQL owner, JSON pointer and scalar data type.</summary>
    [Fact]
    public void UsesTheContainerOwnerAndEscapesThePropertyName()
    {
        DbContextOptions<TicketContext> options = new DbContextOptionsBuilder<TicketContext>()
            .UseOpenEdge("DSN=Offline").Options;
        using TicketContext context = new TicketContext(options);
        string sql = context.Set<Ticket>().Where(ticket => ticket.Details.Priority == 7)
            .Select(ticket => ticket.Details.Subject).ToQueryString();

        Assert.Contains($"\"Support\".\"{OpenEdgeJsonFunctions.FUNCTION_NAME}\"", sql);
        Assert.Contains("'/Topic~1~0subject'", sql);
        Assert.Contains("'/Priority'", sql);
        Assert.Contains("SUBSTRING(NULLIF(", sql);
        Assert.Contains("AS INTEGER)", sql, System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Counting a group preserves the key and includes each matching document.</summary>
    [Fact]
    public void CountByJsonKeyUsesOneRepresentativePerGroup()
    {
        DbContextOptions<TicketContext> options = new DbContextOptionsBuilder<TicketContext>()
            .UseOpenEdge("DSN=Offline").Options;
        using TicketContext context = new TicketContext(options);
        string sql = context.Set<Ticket>().GroupBy(ticket => ticket.Details.Subject)
            .Select(group => new { group.Key, Count = group.Count() }).ToQueryString();

        Assert.Contains("INNER JOIN", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Contains("IS NULL", sql);
        Assert.Contains("GROUP BY \"oe_anchor\".\"Id\"", sql);
        Assert.Contains("HAVING MIN(", sql);
        Assert.DoesNotContain("GROUP BY SUBSTRING(", sql);
    }

    /// <summary>A first member without an explicit order can be read from the representative itself.</summary>
    [Fact]
    public void ProjectsFirstScalarFromTheSameDocumentAsTheGroupKey()
    {
        DbContextOptions<TicketContext> options = new DbContextOptionsBuilder<TicketContext>()
            .UseOpenEdge("DSN=Offline").Options;
        using TicketContext context = new TicketContext(options);
        string sql = context.Set<Ticket>().GroupBy(ticket => ticket.Details.Subject)
            .Select(group => group.First().Details.Priority).ToQueryString();

        Assert.Contains("NOT EXISTS", sql);
        Assert.Contains("'/Priority'", sql);
        Assert.Contains("'/Topic~1~0subject'", sql);
        Assert.DoesNotContain("GROUP BY", sql);
        Assert.DoesNotContain("FETCH FIRST", sql);
    }

    /// <summary>Each group ranks members by the complete primary key before selecting a page.</summary>
    [Fact]
    public void RanksGroupMembersByTheirPrimaryKey()
    {
        DbContextOptions<TicketContext> options = new DbContextOptionsBuilder<TicketContext>()
            .UseOpenEdge("DSN=Offline").Options;
        using TicketContext context = new TicketContext(options);
        string sql = context.Set<Ticket>().GroupBy(ticket => ticket.Details.Subject)
            .Select(group => group.OrderBy(ticket => ticket.Id).Skip(1).Take(5)).ToQueryString();

        Assert.Contains("NOT EXISTS", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Contains(" <= ", sql);
        Assert.DoesNotContain("ROW_NUMBER", sql);
        Assert.DoesNotContain("GROUP BY", sql);
    }

    /// <summary>The representative of each group is its first row in ascending primary-key order.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectsFirstOrderedMemberOfEachJsonGroup(bool defaultWhenEmpty)
    {
        DbContextOptions<TicketContext> options = new DbContextOptionsBuilder<TicketContext>()
            .UseOpenEdge("DSN=Offline").Options;
        using TicketContext context = new TicketContext(options);
        IQueryable<IGrouping<string, Ticket>> groups = context.Set<Ticket>().GroupBy(ticket => ticket.Details.Subject);
        string sql = defaultWhenEmpty
            ? groups.Select(group => group.OrderBy(ticket => ticket.Id).FirstOrDefault()).ToQueryString()
            : groups.Select(group => group.OrderBy(ticket => ticket.Id).First()).ToQueryString();

        Assert.Contains("NOT EXISTS", sql);
        Assert.Contains("\"oe_group\".\"Id\" < ", sql);
        Assert.Contains("'/Topic~1~0subject'", sql);
        Assert.Contains("IS NULL", sql);
        Assert.DoesNotContain("JOIN", sql);
        Assert.DoesNotContain("COUNT(", sql);
        Assert.DoesNotContain("ROW_NUMBER", sql);
        Assert.DoesNotContain("GROUP BY", sql);
    }

    /// <summary>Plain SQL equality leaves every member column null for an unmatched nullable group.</summary>
    [Fact]
    public void PreservesNullsWhenAnOrderedGroupKeyDoesNotMatch()
    {
        DbContextOptions<TicketContext> options = new DbContextOptionsBuilder<TicketContext>()
            .UseOpenEdge("DSN=Offline").Options;
        using TicketContext context = new TicketContext(options);
        string sql = context.Set<Ticket>().GroupBy(ticket => ticket.Details.OptionalCode)
            .Select(group => group.OrderBy(ticket => ticket.Id).FirstOrDefault()).ToQueryString();

        Assert.Contains("CASE", sql);
        Assert.Contains("'/OptionalCode'", sql);
        Assert.Contains("IS NOT NULL", sql);
        Assert.Contains("NOT EXISTS", sql);
        Assert.DoesNotContain("JOIN", sql);
        Assert.DoesNotContain("COUNT(", sql);
    }

    /// <summary>A page with no outer reference keeps its own order and its empty-row marker.</summary>
    [Fact]
    public void ProjectsFirstIndependentDocumentThroughAnOptionalJoin()
    {
        DbContextOptions<TicketContext> options = new DbContextOptionsBuilder<TicketContext>()
            .UseOpenEdge("DSN=Offline").Options;
        using TicketContext context = new TicketContext(options);
        IQueryable<Ticket> tickets = context.Set<Ticket>().AsNoTracking();
        string sql = tickets.OrderBy(ticket => ticket.Id)
            .Select(ticket => tickets.OrderBy(other => other.Id).Select(other => other.Details).FirstOrDefault())
            .ToQueryString();

        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("FETCH FIRST 1 ROWS ONLY", sql);
        Assert.Contains("ORDER BY", sql);
    }

    private sealed class TicketContext(DbContextOptions<TicketContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Ticket>(entity =>
            {
                entity.ToTable("Tickets", "Support");
                entity.OwnsOne(ticket => ticket.Details, details =>
                {
                    details.ToJson();
                    details.OwnedEntityType.SetContainerColumnType("varchar(4096)");
                    details.Property(value => value.Subject).HasJsonPropertyName("Topic/~subject");
                });
            });
        }
    }

    private sealed class Ticket
    {
        public int Id { get; set; }
        public required TicketDetails Details { get; set; }
    }

    private sealed class TicketDetails
    {
        public int Priority { get; set; }
        public int? OptionalCode { get; set; }
        public required string Subject { get; set; }
    }
}
