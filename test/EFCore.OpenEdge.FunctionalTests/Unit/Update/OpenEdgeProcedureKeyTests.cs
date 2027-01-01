using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update
{
    /// <summary>Checks that temporary TPC keys require a shared store-side source on every concrete type.</summary>
    public sealed class OpenEdgeProcedureKeyTests
    {
        /// <summary>A generated key stays temporary until the procedure provides the permanent value.</summary>
        [Fact]
        public void KeyIsTemporaryBeforeTheProcedureRuns()
        {
            using SharedKeyContext context = new SharedKeyContext();
            Assert.True(context.Add(new Child()).Property(row => row.Id).IsTemporary);
        }

        /// <summary>All concrete types have to return a key when a shared allocator is configured.</summary>
        [Fact]
        public void MissingProcedureIsRejected()
        {
            using MissingProcedureContext context = new MissingProcedureContext();
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => context.Model);
            Assert.Contains("must return the shared OpenEdge key", error.Message);
        }

        /// <summary>Ordinary per-table generated keys still receive EF's incompatible TPC identity diagnostic.</summary>
        [Fact]
        public void OrdinaryIdentityStillRaisesDiagnostic()
        {
            using IdentityContext context = new IdentityContext();
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => context.Model);
            Assert.Contains(nameof(RelationalEventId.TpcStoreGeneratedIdentityWarning), error.Message);
        }

        private class Parent
        {
            public int Id { get; set; }
        }

        private sealed class Child : Parent;

        private class IdentityContext : DbContext
        {
            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
                => optionsBuilder.UseOpenEdge("DSN=Offline")
                    .ConfigureWarnings(warnings => warnings.Throw(RelationalEventId.TpcStoreGeneratedIdentityWarning));

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Parent>().UseTpcMappingStrategy().Property(row => row.Id).ValueGeneratedOnAdd();
                modelBuilder.Entity<Child>().ToTable("Children");
            }
        }

        private class MissingProcedureContext : IdentityContext
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                base.OnModelCreating(modelBuilder);
                modelBuilder.Entity<Parent>().Property(row => row.Id).UseOpenEdgeSharedProcedureKey();
                modelBuilder.Entity<Child>().InsertUsingStoredProcedure("InsertChild",
                    procedure => procedure.HasParameter(row => row.Id, parameter => parameter.IsOutput()));
            }
        }

        private sealed class SharedKeyContext : MissingProcedureContext
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                base.OnModelCreating(modelBuilder);
                modelBuilder.Entity<Parent>().InsertUsingStoredProcedure("InsertParent",
                    procedure => procedure.HasParameter(row => row.Id, parameter => parameter.IsOutput()));
            }
        }
    }
}
