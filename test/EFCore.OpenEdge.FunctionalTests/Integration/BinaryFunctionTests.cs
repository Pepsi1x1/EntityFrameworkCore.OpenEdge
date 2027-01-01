using System;
using System.Data.Odbc;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration;

/// <summary>Verifies unsigned byte access through a bounded column on a Java-enabled SQL broker.</summary>
[Collection("OpenEdge database")]
public sealed class BinaryFunctionTests : OpenEdgeTestBase
{
    /// <summary>Byte lookups preserve zero, the sign bit and the maximum CLR byte value.</summary>
    [Fact]
    public void ReadsUnsignedBytesFromAnOptedInColumn()
    {
        string owner = "EFB_" + Guid.NewGuid().ToString("N")[..20].ToUpperInvariant();
        string table = $"\"{owner}\".\"Payloads\"";
        using OdbcConnection connection = new OdbcConnection(base.ConnectionString);
        connection.Open();
        Execute(connection, OpenEdgeBinaryFunctions.CreateSql(owner));
        try
        {
            Execute(connection, $"CREATE TABLE {table} (\"Id\" INTEGER PRIMARY KEY, \"Data\" VARBINARY(20) NOT NULL)");
            try
            {
                Execute(connection, $"INSERT INTO {table} VALUES (1, x'007F80FF')");
                DbContextOptions<PayloadContext> options = new DbContextOptionsBuilder<PayloadContext>()
                    .UseOpenEdge(base.ConnectionString, owner)
                    .Options;
                using PayloadContext context = new PayloadContext(options);
                IQueryable<Payload> rows = context.Set<Payload>().Where(row => row.Data[2] == 128);
                Assert.Contains("\"EF_BYTE_AT\"", rows.ToQueryString());
                Assert.Equal((byte)0, rows.Select(row => row.Data.First()).Single());
                Assert.Equal((byte)127, rows.Select(row => row.Data.ElementAt(1)).Single());
                Assert.Equal("255", rows.Select(row => row.Data[3].ToString()).Single());
            }
            finally
            {
                Execute(connection, $"DROP TABLE {table}");
            }
        }
        finally
        {
            Execute(connection, OpenEdgeBinaryFunctions.DropSql(owner));
        }
    }

    private static void Execute(OdbcConnection connection, string statement)
    {
        using OdbcCommand command = connection.CreateCommand();
        command.CommandText = statement;
        command.ExecuteNonQuery();
    }

    private sealed class PayloadContext(DbContextOptions<PayloadContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Payload>().ToTable("Payloads");
            modelBuilder.Entity<Payload>().Property(row => row.Data).UseOpenEdgeByteAccess(20);
        }
    }

    private sealed class Payload
    {
        public int Id { get; set; }

        public byte[] Data { get; set; } = [];
    }
}
