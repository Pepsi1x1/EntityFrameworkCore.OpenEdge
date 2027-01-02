using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using EntityFrameworkCore.OpenEdge.Metadata.Conventions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;

namespace EntityFrameworkCore.OpenEdge.Migrations.Internal
{
    /// <summary>Generates individual OpenEdge DDL and seed commands for the ODBC driver.</summary>
    public sealed class OpenEdgeMigrationsSqlGenerator(MigrationsSqlGeneratorDependencies dependencies)
        : MigrationsSqlGenerator(dependencies)
    {
        private ISqlGenerationHelper Sql => base.Dependencies.SqlGenerationHelper;

        /// <inheritdoc />
        protected override void Generate(CreateTableOperation operation, IModel model, MigrationCommandListBuilder builder, bool terminate = true)
        {
            StringBuilder body = new StringBuilder();
            CreateTableOperation table = operation;
            for (int index = 0; index < operation.Columns.Count; index++)
            {
                AddColumnOperation column = operation.Columns[index];
                string statement = OpenEdgeIntegerComputation.Compile(operation, column, index + 1);
                if (statement.Length == 0)
                {
                    continue;
                }

                if (!terminate)
                {
                    throw new NotSupportedException("Computed columns require a complete CREATE TABLE statement before their triggers.");
                }

                if (ReferenceEquals(table, operation))
                {
                    table = CopyTable(operation);
                }

                // OpenEdge checks NOT NULL before BEFORE INSERT runs. Supply a valid
                // initial value that both triggers replace, including for direct SQL.
                table.Columns[index] = new AddColumnOperation
                {
                    Name = column.Name,
                    Table = column.Table,
                    Schema = column.Schema,
                    ColumnType = column.ColumnType,
                    ClrType = column.ClrType,
                    IsNullable = column.IsNullable,
                    Comment = column.Comment,
                    DefaultValue = 0
                };
                body.AppendLine(statement);
            }

            if (operation[OpenEdgeStableDumpNameConvention.DUMP_NAME] is object value)
            {
                // OpenEdge checks _Dump-Name uniqueness during CREATE TABLE, before an ALTER
                // could assign a different name. Never rewrite an existing table's dump name.
                string dumpName = OpenEdgeStableDumpNameConvention.Validate(value);
                RelationalTypeMapping mapping = base.Dependencies.TypeMappingSource.GetMapping(typeof(string));
                base.Generate(table, model, builder, terminate: false);
                builder.Append(" PRO_DUMP_NAME ").Append(mapping.GenerateSqlLiteral(dumpName));
                if (terminate)
                {
                    base.EndStatement(builder);
                }
            }
            else
            {
                base.Generate(table, model, builder, terminate);
            }

            if (body.Length != 0)
            {
                this.CreateComputedTriggers(table, body.ToString(), builder);
            }

            if (operation.Comment != null)
            {
                this.SetDescription(operation.Name, operation.Schema, null, operation.Comment, builder);
            }

            foreach (AddColumnOperation column in operation.Columns)
            {
                if (column.Comment != null)
                {
                    this.SetDescription(operation.Name, operation.Schema, column.Name, column.Comment, builder);
                }
            }
        }

        private static CreateTableOperation CopyTable(CreateTableOperation source)
        {
            // Migration operations are reusable when generating scripts and executing migrations.
            CreateTableOperation table = new CreateTableOperation
            {
                Schema = source.Schema,
                Name = source.Name,
                Comment = source.Comment,
                PrimaryKey = source.PrimaryKey
            };
            table.AddAnnotations(source.GetAnnotations());
            table.Columns.AddRange(source.Columns);
            table.CheckConstraints.AddRange(source.CheckConstraints);
            table.ForeignKeys.AddRange(source.ForeignKeys);
            table.UniqueConstraints.AddRange(source.UniqueConstraints);
            return table;
        }

        private void CreateComputedTriggers(CreateTableOperation table, string body, MigrationCommandListBuilder builder)
        {
            string name = this.Sql.DelimitIdentifier(table.Name, table.Schema);
            foreach ((string action, string trigger) in this.ComputedTriggers(name, table.Schema))
            {
                builder.AppendLine($"CREATE TRIGGER {trigger} BEFORE {action} ON {name}")
                    .AppendLine("REFERENCING NEWROW FOR EACH ROW")
                    .AppendLine("BEGIN")
                    .Append(body)
                    .Append("END");
                base.EndStatement(builder);
            }
        }

        private IEnumerable<(string Action, string Trigger)> ComputedTriggers(string table, string schema)
        {
            // Trigger names become Java class names. Keep them valid, stable and within
            // the 32-character identifier limit regardless of the SQL table name.
            byte[] bytes = Encoding.UTF8.GetBytes(table);
            byte[] digest = SHA256.HashData(bytes);
            string suffix = Convert.ToHexString(digest, 0, 10);
            foreach (string action in new[] { "INSERT", "UPDATE" })
            {
                string trigger = this.Sql.DelimitIdentifier($"EF_C_{action[0]}_{suffix}", schema);
                yield return (action, trigger);
            }
        }

        private void DropComputedTriggers(string schema, string table, string column, object source,
            IModel model, MigrationCommandListBuilder builder)
        {
            string name = this.Sql.DelimitIdentifier(table, schema);
            string field = this.Sql.DelimitIdentifier(column);
            ITable target = model?.GetRelationalModel().FindTable(table, schema);
            if (source is not string marker || marker != $"{name}.{field}" || target == null
                || target.Columns.Any(candidate => candidate.ComputedColumnSql != null))
            {
                throw new NotSupportedException("Only the original, dedicated OpenEdge computation triggers can be removed automatically.");
            }

            // The annotation establishes ownership. Never use its contents as SQL or as an object name.
            foreach ((string _, string trigger) in this.ComputedTriggers(name, schema))
            {
                builder.Append("DROP TRIGGER ").Append(trigger);
                base.EndStatement(builder);
            }
        }

        protected override void Generate(DropColumnOperation operation, IModel model, MigrationCommandListBuilder builder, bool terminate = true)
        {
            object source = operation[OpenEdgeRelationalAnnotationProvider.COMPUTED_TRIGGER_COLUMN];
            if (source != null)
            {
                this.DropComputedTriggers(operation.Schema, operation.Table, operation.Name, source, model, builder);
            }

            base.Generate(operation, model, builder, terminate);
        }

        protected override void Generate(EnsureSchemaOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            // OpenEdge schemas identify owners. DDL permissions are checked on the actual object.
        }

        protected override void Generate(DropSchemaOperation operation, IModel model, MigrationCommandListBuilder builder)
            => throw new NotSupportedException("Manage OpenEdge schema owners with the database administration tools.");

        protected override void Generate(CreateIndexOperation operation, IModel model, MigrationCommandListBuilder builder, bool terminate = true)
        {
            if (!string.IsNullOrWhiteSpace(operation.Filter))
            {
                throw new NotSupportedException("OpenEdge cannot create a filtered index.");
            }

            base.Generate(operation, model, builder, terminate);
        }

        protected override void Generate(RenameIndexOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation.Table);
            // Recreating an index would fail if it is the table's default access path.
            string table = this.Sql.DelimitIdentifier(operation.Table, operation.Schema);
            string index = this.Sql.DelimitIdentifier(operation.Name);
            string name = this.Sql.DelimitIdentifier(operation.NewName);
            builder.Append($"ALTER TABLE {table} RENAME INDEX {index} TO {name}");
            base.EndStatement(builder);
        }

        protected override void Generate(DropIndexOperation operation, IModel model, MigrationCommandListBuilder builder, bool terminate = true)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation.Table);
            string index = this.Sql.DelimitIdentifier(operation.Name);
            string table = this.Sql.DelimitIdentifier(operation.Table, operation.Schema);
            builder.Append($"DROP INDEX {index} ON {table}");
            if (terminate)
            {
                base.EndStatement(builder);
            }
        }

        protected override void Generate(RenameTableOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            if (string.IsNullOrWhiteSpace(operation.NewName)
                || (operation.NewSchema != null && !string.Equals(operation.Schema, operation.NewSchema, StringComparison.OrdinalIgnoreCase)))
            {
                throw new NotSupportedException("OpenEdge cannot change a table owner with RENAME TO.");
            }

            string table = this.Sql.DelimitIdentifier(operation.Name, operation.Schema);
            string name = this.Sql.DelimitIdentifier(operation.NewName);
            builder.Append($"ALTER TABLE {table} RENAME TO {name}");
            base.EndStatement(builder);
        }

        protected override void Generate(RenameColumnOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            string table = this.Sql.DelimitIdentifier(operation.Table, operation.Schema);
            string column = this.Sql.DelimitIdentifier(operation.Name);
            string name = this.Sql.DelimitIdentifier(operation.NewName);
            builder.Append($"ALTER TABLE {table} RENAME COLUMN {column} TO {name}");
            base.EndStatement(builder);
        }

        protected override void Generate(AlterTableOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            if (operation.Comment != operation.OldTable.Comment)
            {
                this.SetDescription(operation.Name, operation.Schema, null, operation.Comment, builder);
            }
        }

        protected override void Generate(AddColumnOperation operation, IModel model, MigrationCommandListBuilder builder, bool terminate = true)
        {
            base.Generate(operation, model, builder, terminate);
            if (operation.Comment != null)
            {
                this.SetDescription(operation.Table, operation.Schema, operation.Name, operation.Comment, builder);
            }
        }

        private void SetDescription(string name, string schema, string column, string comment, MigrationCommandListBuilder builder)
        {
            // Both tables and fields store their comments as ABL descriptions. An empty value clears the attribute.
            string table = this.Sql.DelimitIdentifier(name, schema);
            builder.Append($"ALTER TABLE {table}");
            if (column != null)
            {
                builder.Append(" ALTER COLUMN ").Append(this.Sql.DelimitIdentifier(column));
            }

            RelationalTypeMapping mapping = base.Dependencies.TypeMappingSource.GetMapping(typeof(string));
            string literal = mapping.GenerateSqlLiteral(comment ?? string.Empty);
            builder.Append(" SET PRO_DESCRIPTION ").Append(literal);
            base.EndStatement(builder);
        }

        protected override void Generate(AlterColumnOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            ColumnOperation previous = operation.OldColumn;
            string currentType = operation.ColumnType ?? base.GetColumnType(operation.Schema, operation.Table, operation.Name, operation, model);
            string oldType = previous.ColumnType ?? base.GetColumnType(operation.Schema, operation.Table, operation.Name, previous, null);
            string table = this.Sql.DelimitIdentifier(operation.Table, operation.Schema);
            string column = this.Sql.DelimitIdentifier(operation.Name);
            string prefix = $"ALTER TABLE {table} ALTER COLUMN {column}";
            bool retireComputation = previous.ComputedColumnSql != null && operation.ComputedColumnSql == null;
            if (retireComputation)
            {
                object source = previous[OpenEdgeRelationalAnnotationProvider.COMPUTED_TRIGGER_COLUMN];
                this.DropComputedTriggers(operation.Schema, operation.Table, operation.Name, source, model, builder);
            }
            else if (operation.ComputedColumnSql != previous.ComputedColumnSql)
            {
                throw new NotSupportedException("Changing an OpenEdge computed column requires an explicit data migration.");
            }

            if (operation.Collation != previous.Collation)
            {
                string typeName = currentType.Split('(', 2)[0].TrimEnd().ToUpperInvariant();
                if (typeName is not ("CHAR" or "CHARACTER" or "VARCHAR" or "CHAR VARYING" or "CHARACTER VARYING"))
                {
                    throw new NotSupportedException("OpenEdge case sensitivity can only be changed on CHAR and VARCHAR columns.");
                }

                // OpenEdge uses the database collation for every field. Its SQL default is case-sensitive.
                string sensitivity = operation.Collation?.ToUpperInvariant() switch
                {
                    "I" or "_I" => "'N'",
                    null or "S" or "_S" => "'Y'",
                    _ => throw new NotSupportedException("OpenEdge can change case sensitivity with I or S, but cannot switch the database collation.")
                };
                builder.Append(prefix).Append(" SET PRO_CASE_SENSITIVE ").Append(sensitivity);
                base.EndStatement(builder);
            }

            if (!string.Equals(currentType, oldType, StringComparison.OrdinalIgnoreCase)
                && !this.IsImplicitIndexWidth(operation, model, oldType, currentType))
            {
                RelationalTypeMapping oldMapping = base.Dependencies.TypeMappingSource.FindMapping(oldType);
                RelationalTypeMapping newMapping = base.Dependencies.TypeMappingSource.FindMapping(currentType);
                string oldName = oldMapping?.StoreTypeNameBase.ToUpperInvariant();
                string newName = newMapping?.StoreTypeNameBase.ToUpperInvariant();
                if (oldName is "INTEGER" or "INT" && newName == "BIGINT")
                {
                    builder.Append(prefix).Append(" SET PRO_DATA_TYPE BIGINT");
                }
                else if (newName is "VARCHAR" or "CHAR" or "VARBINARY" or "BINARY"
                    && oldName == newName && oldMapping.Size is int oldSize && newMapping.Size is int size && size >= oldSize)
                {
                    string width = size.ToString(CultureInfo.InvariantCulture);
                    builder.Append(prefix).Append(" SET PRO_SQL_WIDTH ").Append(width);
                }
                else
                {
                    throw new NotSupportedException("OpenEdge can widen INTEGER to BIGINT and extend character or binary columns. Other type changes require an explicit data migration.");
                }

                base.EndStatement(builder);
            }

            if (operation.IsNullable != previous.IsNullable)
            {
                builder.Append(prefix).Append(operation.IsNullable ? " SET NULL" : " SET NOT NULL");
                base.EndStatement(builder);
            }

            // Trigger-backed columns have a physical DEFAULT 0 that is absent from the EF model.
            if (retireComputation || operation.DefaultValueSql != previous.DefaultValueSql || !Equals(operation.DefaultValue, previous.DefaultValue))
            {
                builder.Append(prefix);
                if (operation.DefaultValueSql == null && operation.DefaultValue == null)
                {
                    builder.Append(" DROP DEFAULT");
                }
                else
                {
                    builder.Append(" SET");
                    this.DefaultValue(operation.DefaultValue, operation.DefaultValueSql, currentType, builder);
                }

                base.EndStatement(builder);
            }

            if (operation.Comment != previous.Comment)
            {
                this.SetDescription(operation.Table, operation.Schema, operation.Name, operation.Comment, builder);
            }
        }

        private bool IsImplicitIndexWidth(AlterColumnOperation operation, IModel model, string oldType, string newType)
        {
            // EF gives new string keys a shorter default width. OpenEdge indexes
            // the actual value, so adding an index can retain a wider column
            // without truncating existing data or changing nullability rules.
            if (model == null || operation.ClrType != typeof(string) || operation.OldColumn.ClrType != typeof(string)
                || operation.MaxLength != null || operation.OldColumn.MaxLength != null)
            {
                return false;
            }

            IRelationalTypeMappingSource mappings = base.Dependencies.TypeMappingSource;
            string conventional = mappings.GetMapping(typeof(string)).StoreType;
            string indexed = mappings.FindMapping(typeof(string), storeTypeName: null, keyOrIndex: true)?.StoreType;
            if (!string.Equals(oldType, conventional, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(newType, indexed, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            ITable table = model.GetRelationalModel().FindTable(operation.Table, operation.Schema);
            IColumn column = table?.FindColumn(operation.Name);
            return column != null && column.PropertyMappings.Any()
                && column.PropertyMappings.All(mapping => mapping.Property.GetMaxLength() == null
                    && mapping.Property.FindAnnotation(RelationalAnnotationNames.ColumnType) == null)
                && (table.Indexes.Any(index => index.Columns.Contains(column))
                    || table.UniqueConstraints.Any(constraint => constraint.Columns.Contains(column)));
        }

        protected override void ColumnDefinition(
            string schema, string table, string name, ColumnOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            string type = operation.ColumnType ?? base.GetColumnType(schema, table, name, operation, model);
            string baseType = type.Split('(', 2)[0].TrimEnd().ToUpperInvariant();
            if (operation.IsStored != false && baseType is "INTEGER" or "INT"
                && int.TryParse(operation.ComputedColumnSql, NumberStyles.Integer, CultureInfo.InvariantCulture, out int constant))
            {
                // A constant integer expression has no row dependencies. The default supplies
                // its value on insert and the constraint also enforces it on direct SQL updates.
                string column = this.Sql.DelimitIdentifier(name);
                string literal = constant.ToString(CultureInfo.InvariantCulture);
                builder.Append($"{column} {type} NOT NULL DEFAULT {literal} CHECK ({column} = {literal})");
                return;
            }

            bool implicitNull = baseType is "CLOB" or "BLOB" or "LVARCHAR" or "LVARBINARY"
                || operation.DefaultValue != null || operation.DefaultValueSql != null;
            if (operation.IsNullable && implicitNull && operation.ComputedColumnSql == null && operation.Collation == null)
            {
                // NULL conflicts with a DEFAULT clause and is invalid on long columns.
                // Both forms are nullable by default.
                string column = this.Sql.DelimitIdentifier(name);
                builder.Append(column).Append(" ").Append(type);
                this.DefaultValue(operation.DefaultValue, operation.DefaultValueSql, type, builder);
                return;
            }

            base.ColumnDefinition(schema, table, name, operation, model, builder);
        }

        protected override void DefaultValue(object defaultValue, string defaultValueSql, string columnType, MigrationCommandListBuilder builder)
        {
            // ODBC date escapes work in DML, but OpenEdge requires quoted constants in column defaults.
            string literal = defaultValueSql ?? defaultValue switch
            {
                DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DateTime stamp => stamp.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
                TimeOnly time => time.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                _ => null
            };
            if (literal == null)
            {
                base.DefaultValue(defaultValue, null, columnType, builder);
                return;
            }

            builder.Append(" DEFAULT ");
            if (defaultValueSql != null)
            {
                builder.Append(defaultValueSql);
            }
            else
            {
                builder.Append("'").Append(literal).Append("'");
            }
        }

        protected override void ForeignKeyConstraint(AddForeignKeyOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            if ((operation.OnDelete is not (ReferentialAction.NoAction or ReferentialAction.Restrict)
                    && !HasTrackedCascade(operation, model))
                || operation.OnUpdate is not (ReferentialAction.NoAction or ReferentialAction.Restrict))
            {
                throw new NotSupportedException("OpenEdge foreign keys cannot cascade in the database. Configure ClientCascade or NoAction.");
            }

            string principal = this.Sql.DelimitIdentifier(operation.PrincipalTable, operation.PrincipalSchema);
            if (operation.Name != null)
            {
                string constraint = this.Sql.DelimitIdentifier(operation.Name);
                builder.Append("CONSTRAINT ").Append(constraint).Append(" ");
            }

            string columns = base.ColumnList(operation.Columns);
            builder.Append($"FOREIGN KEY ({columns}) REFERENCES {principal}");
            if (operation.PrincipalColumns is { Length: > 0 })
            {
                string keys = base.ColumnList(operation.PrincipalColumns);
                builder.Append($" ({keys})");
            }
        }

        private static bool HasTrackedCascade(AddForeignKeyOperation operation, IModel model)
        {
            // Keep the database FK restrictive. Only a matching ownership or TPT
            // link can rely on the deletion order EF enforces for tracked rows.
            if (model == null || operation.OnDelete != ReferentialAction.Cascade || operation.Name == null)
            {
                return false;
            }

            ITable table = model.GetRelationalModel().FindTable(operation.Table, operation.Schema);
            IForeignKeyConstraint constraint = table?.ForeignKeyConstraints.FirstOrDefault(candidate =>
                candidate.Name == operation.Name && candidate.PrincipalTable.Name == operation.PrincipalTable
                && candidate.PrincipalTable.Schema == operation.PrincipalSchema
                && candidate.Columns.Select(column => column.Name).SequenceEqual(operation.Columns)
                && (operation.PrincipalColumns is not { Length: > 0 }
                    || candidate.PrincipalColumns.Select(column => column.Name).SequenceEqual(operation.PrincipalColumns)));
            return constraint != null && constraint.MappedForeignKeys.Any()
                && constraint.MappedForeignKeys.All(key => key.RequiresCascadeMetadata());
        }

        protected override void Generate(CreateSequenceOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            string sequence = this.SequenceName(operation.Name, operation.Schema);
            // START WITH is the current value in OpenEdge. NEXTVAL increments before returning.
            long seed = SequenceSeed(operation.StartValue, operation.IncrementBy, operation.MinValue, operation.MaxValue);
            builder.Append($"CREATE SEQUENCE {sequence} START WITH ")
                .Append(seed.ToString(CultureInfo.InvariantCulture))
                .Append(", INCREMENT BY ").Append(operation.IncrementBy.ToString(CultureInfo.InvariantCulture));
            if (operation.MinValue is long min)
            {
                builder.Append(", MINVALUE ").Append(min.ToString(CultureInfo.InvariantCulture));
            }

            if (operation.MaxValue is long max)
            {
                builder.Append(", MAXVALUE ").Append(max.ToString(CultureInfo.InvariantCulture));
            }

            if (operation.IsCyclic)
            {
                builder.Append(", CYCLE");
            }

            base.EndStatement(builder);
        }

        protected override void Generate(AlterSequenceOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            SequenceOperation previous = operation.OldSequence;
            string name = this.SequenceName(operation.Name, operation.Schema);
            if (operation.IncrementBy != previous.IncrementBy)
            {
                string increment = operation.IncrementBy.ToString(CultureInfo.InvariantCulture);
                this.AlterSequence(name, "INCREMENT BY " + increment, builder);
            }

            if (operation.MinValue != previous.MinValue)
            {
                string min = operation.MinValue?.ToString(CultureInfo.InvariantCulture);
                this.AlterSequence(name, min == null ? "NOMINVALUE" : "MINVALUE " + min, builder);
            }

            if (operation.MaxValue != previous.MaxValue)
            {
                string max = operation.MaxValue?.ToString(CultureInfo.InvariantCulture);
                this.AlterSequence(name, max == null ? "NOMAXVALUE" : "MAXVALUE " + max, builder);
            }

            if (operation.IsCyclic != previous.IsCyclic)
            {
                this.AlterSequence(name, operation.IsCyclic ? "CYCLE" : "NOCYCLE", builder);
            }
        }

        protected override void Generate(RestartSequenceOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            ISequence sequence = model?.FindSequence(operation.Name, operation.Schema)
                ?? throw new NotSupportedException("RestartSequence needs the sequence increment in the target model. Declare the sequence with HasSequence.");
            long first = operation.StartValue ?? sequence.StartValue;
            long seed = SequenceSeed(first, sequence.IncrementBy, sequence.MinValue, sequence.MaxValue);
            string name = this.SequenceName(operation.Name, operation.Schema);
            string current = seed.ToString(CultureInfo.InvariantCulture);
            if (first == sequence.StartValue)
            {
                // OpenEdge keeps the catalog's initial value separate from the
                // live counter. A model change needs both. A one-off restart at
                // some other value must leave the declared start unchanged.
                this.AlterSequence(name, "START WITH " + current, builder);
            }

            this.AlterSequence(name, "CURRVAL " + current, builder);
        }

        /// <inheritdoc />
        protected override void Generate(DropSequenceOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            builder.Append("DROP SEQUENCE ").Append(this.SequenceName(operation.Name, operation.Schema));
            base.EndStatement(builder);
        }

        protected override void Generate(RenameSequenceOperation operation, IModel model, MigrationCommandListBuilder builder)
            => throw new NotSupportedException("OpenEdge cannot rename a sequence. Create a new sequence and explicitly transfer the current value.");

        // OpenEdge creates an unqualified sequence in the current schema, but
        // only PUB can own sequences. Never redirect an explicit owner.
        private string SequenceName(string name, string schema)
            => this.Sql.DelimitIdentifier(name, schema ?? "PUB");

        private void AlterSequence(string name, string option, MigrationCommandListBuilder builder)
        {
            // Each ALTER accepts only one SET option.
            builder.Append($"ALTER SEQUENCE {name} SET {option}");
            base.EndStatement(builder);
        }

        private static long SequenceSeed(long first, int increment, long? minimum, long? maximum)
        {
            long seed = checked(first - increment);
            if (increment == 0 || seed < minimum || seed > maximum || first < minimum || first > maximum)
            {
                throw new ArgumentOutOfRangeException(nameof(first),
                    "The increment must be nonzero and both the first value and its predecessor must fit the OpenEdge sequence bounds.");
            }

            return seed;
        }

        protected override void Generate(SqlOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            // A trailing semicolon can be part of a line comment. Keep comments intact for scripts and diagnostics.
            string sql = OpenEdgeMigrationSql.IsCommentOnly(operation.Sql)
                ? operation.Sql
                : operation.Sql.TrimEnd().TrimEnd(';');
            builder.Append(sql);
            base.EndStatement(builder, operation.SuppressTransaction);
        }

        protected override void Generate(InsertDataOperation operation, IModel model, MigrationCommandListBuilder builder, bool terminate = true)
        {
            IEnumerable<IReadOnlyModificationCommand> rows = base.GenerateModificationCommands(operation, model);
            this.GenerateRows(rows, builder);
        }

        protected override void Generate(UpdateDataOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            IEnumerable<IReadOnlyModificationCommand> rows = base.GenerateModificationCommands(operation, model);
            this.GenerateRows(rows, builder);
        }

        protected override void Generate(DeleteDataOperation operation, IModel model, MigrationCommandListBuilder builder)
        {
            IEnumerable<IReadOnlyModificationCommand> rows = base.GenerateModificationCommands(operation, model);
            this.GenerateRows(rows, builder);
        }

        private void GenerateRows(IEnumerable<IReadOnlyModificationCommand> rows, MigrationCommandListBuilder builder)
        {
            foreach (IReadOnlyModificationCommand row in rows)
            {
                StringBuilder command = new StringBuilder();
                switch (row.EntityState)
                {
                    case EntityState.Added:
                        base.SqlGenerator.AppendInsertOperation(command, row, 0);
                        break;
                    case EntityState.Modified:
                        base.SqlGenerator.AppendUpdateOperation(command, row, 0);
                        break;
                    case EntityState.Deleted:
                        base.SqlGenerator.AppendDeleteOperation(command, row, 0);
                        break;
                    default:
                        throw new InvalidOperationException($"Unexpected migration row state {row.EntityState}.");
                }

                string sql = command.ToString();
                builder.Append(sql);
                base.EndStatement(builder);
            }
        }
    }
}
