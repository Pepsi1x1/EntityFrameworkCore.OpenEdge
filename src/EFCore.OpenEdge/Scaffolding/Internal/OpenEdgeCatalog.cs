using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Data.Odbc;
using System.Globalization;
using System.Linq;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;
using Microsoft.Extensions.Logging;

namespace EntityFrameworkCore.OpenEdge.Scaffolding.Internal
{
    /// <summary>
    /// Reads one catalog snapshot. All state is per operation because the EF factory is a singleton.
    /// </summary>
    internal sealed class OpenEdgeCatalog
    {
        private readonly DbConnection connection;
        private readonly ILogger logger;
        private readonly HashSet<string> selectedSchemas;
        private readonly HashSet<string> selectedTables;
        private readonly Dictionary<(string Schema, string Name), DatabaseTable> tables =
            new Dictionary<(string Schema, string Name), DatabaseTable>();
        private readonly Dictionary<(string Schema, string Table, string Name), DatabaseColumn> characterColumns =
            new Dictionary<(string Schema, string Table, string Name), DatabaseColumn>();

        internal OpenEdgeCatalog(DbConnection connection, DatabaseModelFactoryOptions options, ILogger logger)
        {
            this.connection = connection;
            this.logger = logger;
            this.selectedSchemas = options.Schemas.Select(NormalizeIdentifier).ToHashSet(StringComparer.OrdinalIgnoreCase);
            this.selectedTables = options.Tables.Select(NormalizeIdentifier).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        internal DatabaseModel ReadModel()
        {
            DatabaseModel model = new DatabaseModel
            {
                DatabaseName = this.connection.Database,
                DefaultSchema = "PUB"
            };

            this.ReadTables(model);
            if (this.characterColumns.Count > 0)
            {
                this.ReadCollations();
            }

            if (model.Tables.Count > 0)
            {
                this.ReadIndexes();
                this.ReadPrimaryIndexes();
                this.ReadForeignKeys();
            }

            if (this.selectedTables.Count == 0 || this.selectedSchemas.Count > 0)
            {
                this.ReadSequences(model);
            }

            this.ReportMissingObjects(model);
            return model;
        }

        private static string NormalizeIdentifier(string identifier)
        {
            string[] parts = identifier.Split('.', StringSplitOptions.TrimEntries);
            return string.Join('.', parts.Select(part => part.Trim('"', '[', ']')));
        }

        private bool IncludeTable(string schema, string name)
        {
            if (name.Equals(HistoryRepository.DefaultTableName, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // EF takes the union of explicit table and schema selections.
            return (this.selectedTables.Count == 0 && this.selectedSchemas.Count == 0)
                || this.selectedSchemas.Contains(schema)
                || this.selectedTables.Contains(name)
                || this.selectedTables.Contains($"{schema}.{name}");
        }

        private void ReadTables(DatabaseModel model)
        {
            using DbCommand command = this.connection.CreateCommand();
            command.CommandText = """
                SELECT t.owner, t.tbl, t.tbltype, t.description, c.col, c.coltype, c.width,
                       c.scale, c.nullflag, c.dflt_value, c.description
                FROM sysprogress.systables_full t
                JOIN sysprogress.syscolumns_full c ON c.owner = t.owner AND c.tbl = t.tbl
                WHERE t.tbltype IN ('T', 'V') AND t.owner <> 'SYSPROGRESS'
                ORDER BY t.owner, t.tbl, c.id
                """;

            using DbDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                string schema = reader.GetString(0);
                string name = reader.GetString(1);
                if (!this.IncludeTable(schema, name))
                {
                    continue;
                }

                if (!this.tables.TryGetValue((schema, name), out DatabaseTable table))
                {
                    table = reader.GetString(2) == "V" ? new DatabaseView() : new DatabaseTable();
                    table.Database = model;
                    table.Schema = schema;
                    table.Name = name;
                    table.Comment = ReadComment(reader, 3);
                    this.tables.Add((schema, name), table);
                    model.Tables.Add(table);
                }

                string dataType = reader.GetString(5).ToLowerInvariant();
                int width = reader.IsDBNull(6) ? 0 : reader.GetInt32(6);
                int scale = reader.IsDBNull(7) ? 0 : reader.GetInt32(7);
                string defaultValue = ReadOptionalText(reader, 9);
                DatabaseColumn column = new DatabaseColumn
                {
                    Table = table,
                    Name = reader.GetString(4),
                    StoreType = GetStoreType(dataType, width, scale),
                    IsNullable = reader.GetString(8) == "Y",
                    DefaultValueSql = table is DatabaseView ? null : GetDefaultSql(dataType, defaultValue),
                    Comment = ReadComment(reader, 10)
                };
                table.Columns.Add(column);
                if (table is not DatabaseView && dataType is "character" or "varchar")
                {
                    this.characterColumns.Add((schema, name, column.Name), column);
                }
            }
        }

        private void ReadCollations()
        {
            // SYSCOLUMNS_FULL.collation reports the database name even for COLLATE I.
            // Only character columns use _Fld-case. SQL's case-sensitive default needs no annotation.
            using DbCommand command = this.connection.CreateCommand();
            command.CommandText = """
                SELECT t."_Owner", t."_File-name", f."_Field-name"
                FROM PUB."_Field" f
                JOIN PUB."_File" t ON f."_File-recid" = t.rowid
                WHERE f."_Fld-case" = 0 AND t."_Owner" IS NOT NULL
                """;
            try
            {
                using DbDataReader reader = command.ExecuteReader();
                while (reader.Read())
                {
                    string schema = reader.GetString(0);
                    string table = reader.GetString(1);
                    string name = reader.GetString(2);
                    if (this.characterColumns.TryGetValue((schema, table, name), out DatabaseColumn column))
                    {
                        column.Collation = "I";
                    }
                }
            }
            catch (OdbcException exception) when (IsAccessDenied(exception))
            {
                this.logger.LogWarning("OpenEdge denied access to PUB._File or PUB._Field. Column case sensitivity could not be scaffolded.");
            }
        }

        private static bool IsAccessDenied(OdbcException exception)
            => exception.Errors.Count != 0 && exception.Errors.Cast<OdbcError>().All(error =>
                error.NativeError is -20228 or 20228 || error.SQLState is "28817" or "42501");

        private static string ReadOptionalText(DbDataReader reader, int ordinal)
            => reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

        private static string ReadComment(DbDataReader reader, int ordinal)
        {
            string comment = ReadOptionalText(reader, ordinal);
            return string.IsNullOrWhiteSpace(comment) ? null : comment;
        }

        private static string GetStoreType(string dataType, int width, int scale)
            => dataType switch
            {
                // Match the code-first mapping so a scaffolded string retains its fixed-length facet.
                "character" when width > 0 => $"CHAR({width})",
                "varchar" when width > 0 => $"VARCHAR({width})",
                "binary" or "varbinary" when width > 0 => $"{dataType}({width})",
                "numeric" or "decimal" when width > 0 => $"decimal({width},{scale})",
                "lvarchar" => width > 0 ? $"clob({width})" : "clob",
                "lvarbinary" => width > 0 ? $"blob({width})" : "blob",
                "timestamp_timezone" => "timestamp with time zone",
                _ => dataType
            };

        private static string GetDefaultSql(string dataType, string value)
        {
            if (value is null)
            {
                return null;
            }

            // The catalog removes SQL quotes, including the quotes around an empty character literal.
            bool isCharacter = dataType is "varchar" or "character" or "lvarchar";
            if (!isCharacter && string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            // The catalog also reports date and time functions such as SYSDATE without quotes.
            bool isTemporal = dataType is "date" or "timestamp" or "time" or "timestamp_timezone";
            if (isCharacter || (isTemporal && char.IsDigit(value[0])))
            {
                string escapedValue = value.Replace("'", "''", StringComparison.Ordinal);
                return $"'{escapedValue}'";
            }

            return value;
        }

        private void ReadIndexes()
        {
            using DbCommand command = this.connection.CreateCommand();
            command.CommandText = """
                SELECT i.tblowner, i.tbl, i.idxname, i.colname, i.idxtype, i.idxorder,
                       k.cnstrtype, k.cnstrname, i.idxseq
                FROM sysprogress.sysindexes i
                JOIN sysprogress.systables t ON t.owner = i.tblowner AND t.tbl = i.tbl
                LEFT JOIN sysprogress.sys_tbl_constrs k
                    ON k.owner = i.tblowner AND k.tblname = i.tbl AND k.idxname = i.idxname
                WHERE t.tbltype = 'T' AND i.active = 1 AND i.colname <> ''
                    AND (i.wordidx IS NULL OR i.wordidx = 0)
                ORDER BY i.tblowner, i.tbl, i.idxname, i.idxseq
                """;

            using DbDataReader reader = command.ExecuteReader();
            IList<DatabaseColumn> columns = null;
            DatabaseIndex index = null;
            while (reader.Read())
            {
                string schema = reader.GetString(0);
                string name = reader.GetString(1);
                if (!this.tables.TryGetValue((schema, name), out DatabaseTable table))
                {
                    continue;
                }

                // Index components are zero-based. Keep a constraint's own name instead of its backing index name.
                if (reader.GetInt32(8) == 0)
                {
                    index = null;
                    string constraintName = ReadOptionalText(reader, 7);
                    switch (ReadOptionalText(reader, 6))
                    {
                        case "P":
                            table.PrimaryKey = new DatabasePrimaryKey { Table = table, Name = constraintName };
                            columns = table.PrimaryKey.Columns;
                            break;
                        case "U":
                            DatabaseUniqueConstraint unique = new DatabaseUniqueConstraint { Table = table, Name = constraintName };
                            table.UniqueConstraints.Add(unique);
                            columns = unique.Columns;
                            break;
                        default:
                            index = new DatabaseIndex
                            {
                                Table = table,
                                Name = reader.GetString(2),
                                IsUnique = reader.GetString(4) == "U"
                            };
                            table.Indexes.Add(index);
                            columns = index.Columns;
                            break;
                    }
                }

                string columnName = reader.GetString(3);
                DatabaseColumn column = FindColumn(table, columnName);
                columns.Add(column);
                index?.IsDescending.Add(reader.GetString(5) == "D");
            }
        }

        private void ReadPrimaryIndexes()
        {
            // ABL tables can have a primary index without an SQL PRIMARY KEY constraint.
            // Only a unique index of required fields can identify rows reliably for EF tracking.
            if (!this.tables.Values.Any(table => table.PrimaryKey is null && table.Indexes.Any(index => index.IsUnique)))
            {
                return;
            }

            using DbCommand command = this.connection.CreateCommand();
            command.CommandText = """
                SELECT t.owner, t.tbl, i."_Index-name"
                FROM sysprogress.systables_full t
                JOIN PUB."_Index" i ON i.rowid = t.prime_index
                WHERE t.tbltype = 'T' AND i."_Unique" = 1
                """;

            using DbDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                string schema = reader.GetString(0);
                string name = reader.GetString(1);
                if (!this.tables.TryGetValue((schema, name), out DatabaseTable table) || table.PrimaryKey is not null)
                {
                    continue;
                }

                string indexName = reader.GetString(2);
                DatabaseIndex index = table.Indexes.FirstOrDefault(candidate => candidate.Name == indexName);
                if (index is null || !index.IsUnique || index.Columns.Any(column => column.IsNullable))
                {
                    continue;
                }

                DatabasePrimaryKey key = new DatabasePrimaryKey { Table = table, Name = indexName };
                foreach (DatabaseColumn column in index.Columns)
                {
                    key.Columns.Add(column);
                }

                table.PrimaryKey = key;
                table.Indexes.Remove(index);
            }
        }

        private void ReadForeignKeys()
        {
            using DbCommand command = this.connection.CreateCommand();
            command.CommandText = """
                SELECT f.owner, f.tblname, f.cnstrname, f.refowner, f.reftblname, d.colname, p.colname,
                       d.colposition
                FROM sysprogress.sys_ref_constrs f
                JOIN sysprogress.sys_keycol_usage d
                    ON d.owner = f.owner AND d.tblname = f.tblname AND d.cnstrname = f.cnstrname
                JOIN sysprogress.sys_keycol_usage p
                    ON p.owner = f.refowner AND p.tblname = f.reftblname
                    AND p.cnstrname = f.refcnstrname AND p.colposition = d.colposition
                ORDER BY f.owner, f.tblname, f.cnstrname, d.colposition
                """;

            using DbDataReader reader = command.ExecuteReader();
            DatabaseForeignKey foreignKey = null;
            while (reader.Read())
            {
                string schema = reader.GetString(0);
                string name = reader.GetString(1);
                string principalSchema = reader.GetString(3);
                string principalName = reader.GetString(4);
                if (!this.tables.TryGetValue((schema, name), out DatabaseTable table)
                    || !this.tables.TryGetValue((principalSchema, principalName), out DatabaseTable principal))
                {
                    continue;
                }

                if (reader.GetInt32(7) == 0)
                {
                    foreignKey = new DatabaseForeignKey
                    {
                        Name = reader.GetString(2),
                        Table = table,
                        PrincipalTable = principal,
                        OnDelete = ReferentialAction.NoAction
                    };
                    table.ForeignKeys.Add(foreignKey);
                }

                string dependentColumn = reader.GetString(5);
                string principalColumn = reader.GetString(6);
                DatabaseColumn dependent = FindColumn(table, dependentColumn);
                DatabaseColumn referenced = FindColumn(principal, principalColumn);
                foreignKey.Columns.Add(dependent);
                foreignKey.PrincipalColumns.Add(referenced);
            }
        }

        private static DatabaseColumn FindColumn(DatabaseTable table, string name)
            => table.Columns.Single(column => column.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        private void ReadSequences(DatabaseModel model)
        {
            using DbCommand command = this.connection.CreateCommand();
            command.CommandText = """
                SELECT "seq-owner", "seq-name", "seq-init", "seq-incr", "seq-min", "seq-max", "cycle-ok"
                FROM sysprogress.syssequences
                ORDER BY "seq-owner", "seq-name"
                """;

            using DbDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                string schema = ReadOptionalText(reader, 0) ?? model.DefaultSchema;
                if (this.selectedSchemas.Count != 0 && !this.selectedSchemas.Contains(schema))
                {
                    continue;
                }

                long increment = Convert.ToInt64(reader.GetValue(3), CultureInfo.InvariantCulture);
                if (increment is > int.MaxValue or < int.MinValue)
                {
                    this.logger.LogWarning("Sequence {Name} has an increment outside the range supported by EF.", reader.GetString(1));
                    continue;
                }

                // OpenEdge adds the increment before returning NEXTVAL. EF stores that first returned value.
                long initialValue = reader.GetInt64(2);
                DatabaseSequence sequence = new DatabaseSequence
                {
                    Database = model,
                    Schema = schema,
                    Name = reader.GetString(1),
                    StoreType = "bigint",
                    StartValue = checked(initialValue + increment),
                    IncrementBy = (int)increment,
                    MinValue = reader.GetInt64(4),
                    MaxValue = reader.GetInt64(5),
                    IsCyclic = reader.GetBoolean(6)
                };
                model.Sequences.Add(sequence);
            }
        }

        private void ReportMissingObjects(DatabaseModel model)
        {
            foreach (DatabaseTable table in model.Tables)
            {
                this.selectedSchemas.Remove(table.Schema);
                this.selectedTables.Remove(table.Name);
                this.selectedTables.Remove($"{table.Schema}.{table.Name}");
            }

            foreach (DatabaseSequence sequence in model.Sequences)
            {
                this.selectedSchemas.Remove(sequence.Schema);
            }

            foreach (string name in this.selectedTables)
            {
                this.logger.LogWarning("No OpenEdge table or view matched {Name}.", name);
            }

            foreach (string name in this.selectedSchemas)
            {
                this.logger.LogWarning("No OpenEdge objects matched schema {Name}.", name);
            }
        }
    }
}
