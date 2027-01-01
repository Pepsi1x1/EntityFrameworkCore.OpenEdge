using System;
using System.Collections.Generic;
using System.Data.Odbc;
using System.Linq;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Checks changing relational connection strings at runtime.</summary>
public sealed class TwoDatabasesOpenEdgeTest(OpenEdgeTwoStoresFixture fixture)
    : TwoDatabasesTestBase(fixture), IClassFixture<OpenEdgeTwoStoresFixture>, IDisposable
{
    // Keep one model and owner for each case. Only EF's connection switch
    // determines which physical Foo table receives the write.
    private readonly OpenEdgeTestSchema schema = new OpenEdgeTestSchema(
        "EFSPEC_" + Convert.ToHexString(Guid.NewGuid().ToByteArray(), 0, 10));
    private readonly Dictionary<string, string> catalogs = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <inheritdoc />
    protected override string DummyConnectionString => "DSN=OpenEdgeUnused";

    /// <inheritdoc />
    protected override DbContextOptionsBuilder CreateTestOptions(DbContextOptionsBuilder optionsBuilder,
        bool withConnectionString = false, bool withNullConnectionString = false)
        => optionsBuilder.UseOpenEdge(withConnectionString && !withNullConnectionString ? this.DummyConnectionString : null!,
            this.schema.Name).AddInterceptors(this.schema);

    /// <inheritdoc />
    protected override TwoDatabasesWithDataContext CreateBackingContext(string databaseName)
    {
        if (!this.catalogs.TryGetValue(databaseName, out string? connectionString))
        {
            // Single-catalog interceptor cases do not require a second broker.
            connectionString = this.catalogs.Count switch
            {
                0 => OpenEdgeTestDatabase.GetConnectionString(),
                1 => OpenEdgeTestDatabase.GetSecondaryConnectionString(this.catalogs.Values.Single()),
                _ => throw new InvalidOperationException("The fixture supports two distinct catalogs.")
            };
            this.catalogs.Add(databaseName, connectionString);
        }

        DbContextOptions options = ((OpenEdgeTwoStoresFixture)base.Fixture).CreateBackingOptions(connectionString, this.schema);
        return new TwoDatabasesWithDataContext(options);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        List<Exception> errors = [];
        foreach (string connectionString in this.catalogs.Values)
        {
            try
            {
                using OdbcConnection connection = new OdbcConnection(connectionString);
                connection.Open();
                this.schema.Reset(connection);
            }
            catch (Exception error)
            {
                // A cleanup failure on the first broker must not leak the second store.
                errors.Add(error);
            }
        }

        if (errors.Count != 0)
        {
            throw new AggregateException("Unable to clean up the isolated database-switching stores.", errors);
        }
    }
}
