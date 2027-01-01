using System;
using System.Data.Odbc;
using System.Globalization;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities
{
    /// <summary>Limits specification DDL to an explicitly configured disposable local database.</summary>
    internal static class OpenEdgeTestDatabase
    {
        private const string SETTING = "OPENEDGE_SPEC_CONNECTION_STRING";

        internal static string GetConnectionString()
        {
            string? connectionString = Environment.GetEnvironmentVariable(SETTING);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException($"Set {SETTING} to a disposable local OpenEdge specification database.");
            }

            Validate(connectionString);
            return connectionString;
        }

        internal static void CheckCatalog(OdbcConnection connection)
        {
            string database = Validate(connection.ConnectionString);
            if (!string.Equals(connection.Database, database, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("The connected catalog differs from the configured specification database.");
            }
        }

        private static string Validate(string connectionString)
        {
            OdbcConnectionStringBuilder options = new OdbcConnectionStringBuilder(connectionString);
            string database = GetOption(options, "Database");
            string host = GetOption(options, "Host");
            string port = GetOption(options, "Port");
            if (!string.IsNullOrEmpty(options.Dsn)
                || options.ContainsKey("FileDsn") || options.ContainsKey("AlternateServers")
                || !options.Driver.Contains("OpenEdge", StringComparison.OrdinalIgnoreCase)
                || host != "127.0.0.1"
                || !int.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out int number)
                || number is < 1 or > 65535
                || !database.StartsWith("efspec", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"{SETTING} must specify a local OpenEdge driver, 127.0.0.1, a valid TCP port and a database beginning with efspec.");
            }

            return database;
        }

        private static string GetOption(OdbcConnectionStringBuilder options, string name)
            => options.TryGetValue(name, out object? value) ? (string)value : string.Empty;
    }
}
