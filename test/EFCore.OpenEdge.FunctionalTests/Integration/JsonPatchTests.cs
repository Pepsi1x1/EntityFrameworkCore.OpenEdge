#nullable enable

using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration
{
    /// <summary>Checks tracked JSON updates against an actual OpenEdge CLOB.</summary>
    [Collection("OpenEdge database")]
    public sealed class JsonPatchTests : OpenEdgeTestBase
    {
        /// <summary>Separate saves must patch the stored document, including changes made through other contexts.</summary>
        [Fact]
        public async Task SaveChangesPreservesSiblingsAndChecksConcurrencyAsync()
        {
            DbContextOptions<JsonPatchContext> options = base.CreateOptionsBuilder<JsonPatchContext>().Options;
            await using JsonPatchContext context = new JsonPatchContext(options);
            IRelationalDatabaseCreator creator = context.GetService<IRelationalDatabaseCreator>();
            await creator.CreateTablesAsync();
            try
            {
                context.Add(new Ticket
                {
                    Id = 42,
                    Revision = 1,
                    Details = new TicketDetails
                    {
                        Note = "Initial note",
                        Priority = 3,
                        Lines =
                        [
                            new TicketLine { Label = "First" },
                            new TicketLine { Label = "Second" }
                        ]
                    }
                });
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();

                Ticket ticket = await context.Set<Ticket>().SingleAsync();
                await using (JsonPatchContext other = new JsonPatchContext(options))
                {
                    Ticket concurrent = await other.Set<Ticket>().SingleAsync();
                    concurrent.Details.Lines[0].Label = "Changed elsewhere";
                    await other.SaveChangesAsync();
                }

                // This context still holds the old first line. Replacing the CLOB from tracked data would lose the edit.
                ticket.Details.Lines[1].Label = "O'Brien \"second\"";
                context.SaveChanges();
                ticket.Details.Priority = 7;
                await context.SaveChangesAsync();
                ticket.Details.Note = null;
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();

                Ticket saved = await context.Set<Ticket>().SingleAsync();
                Assert.Equal("Changed elsewhere", saved.Details.Lines[0].Label);
                Assert.Equal("O'Brien \"second\"", saved.Details.Lines[1].Label);
                Assert.Equal(7, saved.Details.Priority);
                Assert.Null(saved.Details.Note);

                // Missing and explicitly null properties both materialize as null. Check the stored token too.
                List<string> documents = await context.Database.SqlQueryRaw<string>(
                    "SELECT \"Details\" AS \"Value\" FROM PUB.JSON_PATCH_TEST_PROVIDER").ToListAsync();
                string document = Assert.Single(documents);
                using JsonDocument parsed = JsonDocument.Parse(document);
                Assert.Equal(JsonValueKind.Null, parsed.RootElement.GetProperty("Note").ValueKind);

                await using (JsonPatchContext other = new JsonPatchContext(options))
                {
                    Ticket concurrent = await other.Set<Ticket>().SingleAsync();
                    concurrent.Revision++;
                    await other.SaveChangesAsync();
                }

                saved.Details.Priority = 9;
                await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => context.SaveChangesAsync());
                context.ChangeTracker.Clear();
                Ticket unchanged = await context.Set<Ticket>().SingleAsync();
                Assert.Equal(7, unchanged.Details.Priority);
                Assert.Equal(2, unchanged.Revision);
            }
            finally
            {
                await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.JSON_PATCH_TEST_PROVIDER");
            }
        }

        private sealed class JsonPatchContext(DbContextOptions<JsonPatchContext> options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Ticket>(entity =>
                {
                    entity.ToTable("JSON_PATCH_TEST_PROVIDER");
                    entity.Property(ticket => ticket.Id).ValueGeneratedNever();
                    entity.Property(ticket => ticket.Revision).IsConcurrencyToken();
                    entity.OwnsOne(ticket => ticket.Details, details =>
                    {
                        details.ToJson("Details");
                        details.OwnsMany(value => value.Lines);
                    });
                });
            }
        }

        private sealed class Ticket
        {
            public int Id { get; set; }
            public int Revision { get; set; }
            public required TicketDetails Details { get; set; }
        }

        private sealed class TicketDetails
        {
            public string? Note { get; set; }
            public int Priority { get; set; }
            public List<TicketLine> Lines { get; set; } = new List<TicketLine>();
        }

        private sealed class TicketLine
        {
            public required string Label { get; set; }
        }
    }
}
