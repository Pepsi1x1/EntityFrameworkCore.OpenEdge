using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update
{
    /// <summary>Checks OpenEdge procedure metadata without opening an ODBC connection.</summary>
    public sealed class OpenEdgeProcedureMappingTests
    {
        /// <summary>Update and delete counts follow all declared inputs in both EF and store metadata.</summary>
        [Fact]
        public void ReturnValueMapsToFinalOutputParameter()
        {
            using ProcedureContext context = CreateContext();
            IRelationalModel relational = context.Model.GetRelationalModel();
            IEntityType entity = context.Model.FindEntityType(typeof(ReturnRow));
            IStoredProcedure update = entity.GetUpdateStoredProcedure();
            IStoredProcedure delete = entity.GetDeleteStoredProcedure();

            AssertFinalOutput(relational, update, 2);
            AssertFinalOutput(relational, delete, 1);
            Assert.Equal("RowsAffected", update.Parameters[1].Name);
            Assert.Equal("RowsAffected_1", update.Parameters[2].Name);
        }

        /// <summary>Explicit result columns and output parameter positions remain unchanged.</summary>
        [Fact]
        public void ExplicitRowsAffectedMappingsKeepTheirShape()
        {
            using ProcedureContext context = CreateContext();
            IEntityType entity = context.Model.FindEntityType(typeof(ExplicitRow));
            IStoredProcedure update = entity.GetUpdateStoredProcedure();
            IStoredProcedure delete = entity.GetDeleteStoredProcedure();

            Assert.NotNull(update.FindRowsAffectedResultColumn());
            Assert.Null(update.FindRowsAffectedParameter());
            Assert.Equal(2, update.Parameters.Count);
            Assert.Same(delete.Parameters[0], delete.FindRowsAffectedParameter());
            Assert.Equal(2, delete.Parameters.Count);
        }

        private static void AssertFinalOutput(IRelationalModel relational, IStoredProcedure procedure, int position)
        {
            IStoredProcedureParameter count = procedure.FindRowsAffectedParameter();
            Assert.NotNull(count);
            Assert.False(procedure.IsRowsAffectedReturned);
            IStoreStoredProcedure store = relational.FindStoredProcedure(procedure.Name, procedure.Schema);
            Assert.NotNull(store);
            Assert.Null(store.ReturnValue);
            Assert.Same(store.Parameters[position], count.StoreParameter);
            Assert.Equal(position + 1, procedure.Parameters.Count);
            Assert.Same(count, procedure.Parameters[position]);
            Assert.Equal(ParameterDirection.Output, count.Direction);
            Assert.Equal(position, count.StoreParameter.Position);
            Assert.Equal(ParameterDirection.Output, count.StoreParameter.Direction);
        }

        private static ProcedureContext CreateContext()
        {
            DbContextOptions<ProcedureContext> options = new DbContextOptionsBuilder<ProcedureContext>()
                .UseOpenEdge("DSN=ProcedureMetadata", "PUB")
                .Options;
            return new ProcedureContext(options);
        }

        private sealed class ReturnRow
        {
            public int Id { get; set; }
            public string Name { get; set; }
        }

        private sealed class ExplicitRow
        {
            public int Id { get; set; }
            public string Name { get; set; }
        }

        private sealed class ProcedureContext(DbContextOptions<ProcedureContext> options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                base.OnModelCreating(modelBuilder);
                EntityTypeBuilder<ReturnRow> returned = modelBuilder.Entity<ReturnRow>();
                returned.UpdateUsingStoredProcedure("ReturnRow_Update", procedure =>
                {
                    procedure.HasOriginalValueParameter(row => row.Id);
                    procedure.HasParameter(row => row.Name, parameter => parameter.HasName("RowsAffected"));
                    procedure.HasRowsAffectedReturnValue();
                });
                returned.DeleteUsingStoredProcedure("ReturnRow_Delete", procedure =>
                {
                    procedure.HasOriginalValueParameter(row => row.Id);
                    procedure.HasRowsAffectedReturnValue();
                });

                EntityTypeBuilder<ExplicitRow> declared = modelBuilder.Entity<ExplicitRow>();
                declared.UpdateUsingStoredProcedure("ExplicitRow_Update", procedure =>
                {
                    procedure.HasOriginalValueParameter(row => row.Id);
                    procedure.HasParameter(row => row.Name);
                    procedure.HasRowsAffectedResultColumn();
                });
                declared.DeleteUsingStoredProcedure("ExplicitRow_Delete", procedure =>
                {
                    procedure.HasRowsAffectedParameter();
                    procedure.HasOriginalValueParameter(row => row.Id);
                });
            }
        }
    }
}
