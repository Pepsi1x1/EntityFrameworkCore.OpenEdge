using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Exercises nested filtered includes which EF normally compiles to a correlated OUTER APPLY.</summary>
    public sealed class OpenEdgePagedApplyTests
    {
        /// <summary>Page a room's members before joining badges. Each part of the room key scopes its own page.</summary>
        [Theory]
        [InlineData(1, 2)]
        [InlineData(4, 3)]
        public void PagesTheFirstCollectionBeforeExpandingTheSecond(int skip, int take)
        {
            using MembershipContext context = CreateContext();
            string sql = context.Set<Room>()
                .Include(room => room.Members.Where(member => member.Id > 5)
                    .OrderBy(member => member.Id).Skip(skip).Take(take))
                .ThenInclude(member => member.Badges.Where(badge => badge.Id < 10))
                .ToQueryString();

            Assert.DoesNotContain("APPLY", sql);
            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.DoesNotContain("OFFSET", sql);
            Assert.Contains("SELECT COUNT(*) FROM", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" > 5", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"RoomsId\" = \"\\w+\"[.]\"RoomsId\"", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"RoomsSiteId\" = \"\\w+\"[.]\"RoomsSiteId\"", sql);
            Assert.Contains($"\"oe_position\" > {skip}", sql);
            Assert.Contains($"\"oe_position\" <= {skip + take}", sql);
            Assert.Matches("\"SiteId\" = \"\\w+\"[.]\"RoomsSiteId\"", sql);
            Assert.Matches("\"Id\" = \"\\w+\"[.]\"RoomsId\"", sql);
            Assert.Contains("\"Id\" < 10", sql);
        }

        /// <summary>A nested query in the page predicate cannot be moved outside its own alias scope.</summary>
        [Fact]
        public void PreservesNestedPredicateWithoutLiftingIt()
        {
            using MembershipContext context = CreateContext();
            string sql = context.Set<Room>()
                .Include(room => room.Members.Where(member => member.Badges.Any(badge => badge.Id > member.Id))
                    .OrderBy(member => member.Id).Skip(1).Take(2))
                .ThenInclude(member => member.Badges.Where(badge => badge.Id < 10))
                .ToQueryString();

            Assert.Contains("EXISTS", sql);
            Assert.DoesNotContain("\"oe_position\"", sql);
        }

        private static MembershipContext CreateContext()
        {
            DbContextOptions<MembershipContext> options = new DbContextOptionsBuilder<MembershipContext>()
                .UseOpenEdge("DSN=Offline")
                .Options;
            return new MembershipContext(options);
        }

        private sealed class MembershipContext(DbContextOptions<MembershipContext> options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Room>().HasKey(room => new { room.SiteId, room.Id });
                modelBuilder.Entity<Room>().HasMany(room => room.Members)
                    .WithMany(member => member.Rooms).UsingEntity("Membership");
                modelBuilder.Entity<Member>().HasMany(member => member.Badges)
                    .WithMany(badge => badge.Members).UsingEntity("MemberBadge");
            }
        }

        private sealed class Room
        {
            public int SiteId { get; set; }
            public int Id { get; set; }
            public List<Member> Members { get; set; } = new List<Member>();
        }

        private sealed class Member
        {
            public int Id { get; set; }
            public List<Room> Rooms { get; set; } = new List<Room>();
            public List<Badge> Badges { get; set; } = new List<Badge>();
        }

        private sealed class Badge
        {
            public int Id { get; set; }
            public List<Member> Members { get; set; } = new List<Member>();
        }
    }
}
