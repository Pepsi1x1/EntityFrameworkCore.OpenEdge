using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Data.Odbc;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities
{
    /// <summary>Scopes unqualified SQL and cleanup operations to a single fixture's schema.</summary>
    internal sealed class OpenEdgeTestSchema(string name) : DbConnectionInterceptor
    {
        private readonly HashSet<string> sequences = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal string Name { get; } = name;

        // Nonshared stores use distinct owners even when a fixture replaces EF's model cache key.
        internal static string? GetModelCacheKey(DbContext context)
        {
            IDbContextOptions options = context.GetService<IDbContextOptions>();
            CoreOptionsExtension? core = options.FindExtension<CoreOptionsExtension>();
            return core?.Interceptors?.OfType<OpenEdgeTestSchema>().SingleOrDefault()?.Name;
        }

        internal void TrackSequences(IEnumerable<ISequence> modelSequences)
        {
            // OpenEdge sequences belong to PUB. Never reset a sequence owned by a different fixture.
            foreach (ISequence sequence in modelSequences)
            {
                if (string.Equals(sequence.Schema, "PUB", StringComparison.OrdinalIgnoreCase)
                    && sequence.Name.StartsWith("EFSPEC_", StringComparison.OrdinalIgnoreCase))
                {
                    this.sequences.Add(sequence.Name);
                }
            }
        }

        /// <inheritdoc />
        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
            => this.SelectOwner(connection);

        /// <inheritdoc />
        public override Task ConnectionOpenedAsync(
            DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            this.SelectOwner(connection);
            return Task.CompletedTask;
        }

        internal void SelectOwner(DbConnection connection)
        {
            OpenEdgeTestDatabase.CheckCatalog((OdbcConnection)connection);
            using DbCommand command = connection.CreateCommand();
            command.CommandText = $"SET SCHEMA '{this.Name}'";
            command.ExecuteNonQuery();
        }

        internal void Reset(OdbcConnection connection)
        {
            OpenEdgeTestDatabase.CheckCatalog(connection);
            List<string> statements = new List<string>();
            using (OdbcCommand procedures = connection.CreateCommand())
            {
                procedures.CommandText = """
                    SELECT proc_name, proc_type FROM SYSPROGRESS.SYSPROCEDURES
                    WHERE owner = ? AND proc_type IN ('stored', 'sudf')
                    """;
                procedures.Parameters.Add("owner", OdbcType.VarChar, 32).Value = this.Name;
                using OdbcDataReader reader = procedures.ExecuteReader();
                while (reader.Read())
                {
                    string kind = reader.GetString(1) == "sudf" ? "FUNCTION" : "PROCEDURE";
                    statements.Add($"DROP {kind} \"{this.Name}\".{Quote(reader.GetString(0))}");
                }
            }

            List<string> tables = new List<string>();
            using (OdbcCommand objects = connection.CreateCommand())
            {
                objects.CommandText = """
                    SELECT tbl, tbltype FROM SYSPROGRESS.SYSTABLES
                    WHERE owner = ? AND tbltype IN ('T', 'V')
                    ORDER BY id DESC
                    """;
                objects.Parameters.Add("owner", OdbcType.VarChar, 32).Value = this.Name;
                using OdbcDataReader reader = objects.ExecuteReader();
                while (reader.Read())
                {
                    string table = reader.GetString(0);
                    if (reader.GetString(1) == "V")
                    {
                        statements.Add($"DROP VIEW \"{this.Name}\".{Quote(table)}");
                    }
                    else
                    {
                        tables.Add(table);
                    }
                }
            }

            if (tables.Count > 0)
            {
                this.AddTableDrops(connection, tables, statements);
            }

            if (this.sequences.Count > 0)
            {
                using OdbcCommand sequences = connection.CreateCommand();
                sequences.CommandText = "SELECT \"seq-name\" FROM SYSPROGRESS.SYSSEQUENCES WHERE \"seq-owner\" = 'PUB'";
                using OdbcDataReader reader = sequences.ExecuteReader();
                while (reader.Read())
                {
                    string sequence = reader.GetString(0);
                    if (this.sequences.Contains(sequence))
                    {
                        statements.Add($"DROP SEQUENCE PUB.{Quote(sequence)}");
                    }
                }
            }

            // Close catalog readers before DDL so the driver can acquire schema locks.
            foreach (string statement in statements)
            {
                using OdbcCommand command = connection.CreateCommand();
                command.CommandText = statement;
                command.ExecuteNonQuery();
            }
        }

        private void AddTableDrops(OdbcConnection connection, List<string> tables, List<string> statements)
        {
            using OdbcCommand constraints = connection.CreateCommand();
            constraints.CommandText = """
                SELECT reftblname, tblname, cnstrname FROM SYSPROGRESS.SYS_REF_CONSTRS
                WHERE owner = ? AND refowner = owner AND reftblname <> tblname
                """;
            constraints.Parameters.Add("owner", OdbcType.VarChar, 32).Value = this.Name;
            using OdbcDataReader reader = constraints.ExecuteReader();
            List<(string Principal, string Dependent, string Constraint)> keys = new List<(string, string, string)>();
            while (reader.Read())
            {
                keys.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            }

            // A foreign key can own a table's first index, which OpenEdge forbids dropping separately.
            // Drop dependents before principals. Only cycles require an explicit constraint drop.
            ILookup<string, (string Principal, string Dependent, string Constraint)> dependents =
                keys.ToLookup(key => key.Principal, StringComparer.OrdinalIgnoreCase);
            HashSet<string> visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string table in tables)
            {
                AddDrop(table);
            }

            void AddDrop(string table)
            {
                if (visited.Contains(table))
                {
                    return;
                }

                visiting.Add(table);
                foreach ((string _, string dependent, string constraint) in dependents[table])
                {
                    if (visiting.Contains(dependent))
                    {
                        statements.Add($"ALTER TABLE \"{this.Name}\".{Quote(dependent)} DROP CONSTRAINT {Quote(constraint)}");
                    }
                    else
                    {
                        AddDrop(dependent);
                    }
                }

                visiting.Remove(table);
                visited.Add(table);
                statements.Add($"DROP TABLE \"{this.Name}\".{Quote(table)}");
            }
        }

        private static string Quote(string identifier)
        {
            string escaped = identifier.Replace("\"", "\"\"");
            return $"\"{escaped}\"";
        }
    }
}
