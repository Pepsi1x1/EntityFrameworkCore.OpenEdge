# EntityFrameworkCore.OpenEdge
[![NuGet Version](https://img.shields.io/nuget/v/EntityFrameworkCore.OpenEdge)](https://www.nuget.org/packages/EntityFrameworkCore.OpenEdge)
[![License: Apache-2.0](https://img.shields.io/badge/license-Apache%202.0-blue.svg)](LICENSE)

EntityFrameworkCore.OpenEdge is an **Entity Framework Core 11 provider** for Progress OpenEdge databases via **ODBC**. Version 11.0.0 requires **.NET 11** and **EF Core 11.0.1** or a later 11.x patch.

> ⚠️ **Status:** This library is under active development. While it is already used in production scenarios, you may still encounter bugs or missing edge-cases. Please [open an issue](https://github.com/alexwiese/EntityFrameworkCore.OpenEdge/issues) if you run into problems.

---

## Quick Start

### Install
```bash
dotnet add package EntityFrameworkCore.OpenEdge --version 11.0.0
```

### DSN-less connection
```csharp
optionsBuilder.UseOpenEdge(
    "Driver=Progress OpenEdge 11.7 Driver;" +
    "HOST=localhost;PORT=10000;UID=<user>;PWD=<password>;DIL=1;Database=<db>");
```

### Using a DSN
```csharp
optionsBuilder.UseOpenEdge("dsn=MyDb;password=mypassword");
```

### Custom schema (defaults to "pub")
```csharp
optionsBuilder.UseOpenEdge(
    connectionString: "dsn=MyDb;password=mypassword",
    defaultSchema: "myschema");
```

### Reverse-engineer an existing database
```powershell
Scaffold-DbContext "Name=ConnectionStrings:OpenEdgeConnection" EntityFrameworkCore.OpenEdge -OutputDir Models -NoOnConfiguring
```

---

## Provider features

| Area | OpenEdge support |
|---|---|
| Queries | Filtering, projections, ordering, grouping, aggregates, joins, includes, subqueries, `Any`, `All`, and paging |
| Expressions | String matching and trimming, date and time components, date arithmetic, mathematical functions and boolean expressions |
| Tracked writes | Synchronous and asynchronous inserts, updates and deletes, concurrency tokens and read-back of generated non-key columns |
| Set-based writes | `ExecuteUpdate` and `ExecuteDelete` for translatable queries on a single target table |
| Keys | Supplied keys, composite keys, and numeric values from OpenEdge sequences |
| Model and schema | Default and explicit owners, table creation, indexes, constraints, migrations, history locking and seed data |
| Scaffolding | Tables, views, columns, keys, ordered indexes, relationships and sequences from the SQL catalog |
| Connections | Connection strings, caller-owned ODBC connections, timeouts and explicit transactions |

### Configure a connection

Use an ODBC driver that matches the application process architecture. Supply the connection string through application configuration. The default owner is `pub`. The same context type can use different owners.

```csharp
optionsBuilder
    .UseOpenEdge(connectionString, defaultSchema: "PUB")
    .ConfigureOpenEdge(provider => provider
        .CommandTimeout(30)
        .MigrationsHistoryTable("__EFMigrationsHistory", "PUB"));
```

An existing `OdbcConnection` can be passed to `UseOpenEdge(connection)`. The caller retains ownership unless `contextOwnsConnection: true` is specified. Check the active provider with `context.Database.IsOpenEdge()`.

### Collection parameters

OpenEdge binds a collection such as `EF.Parameter(ids).Contains(row.Id)` through EF’s per-element parameter expansion. Each positional ODBC marker holds a scalar. The number of markers can change with the collection size, even when the collection mode is `Parameter`. An explicit `EF.Constant(ids)` still produces SQL literals.

### Keys and concurrency

OpenEdge cannot compare BLOB or CLOB values in a concurrency predicate. Use a bounded `VARBINARY` or `VARCHAR` column for comparisons. Binary concurrency tokens with no configured type or size now default to `VARBINARY(31995)` unless they participate in a key or index. Review the migration and existing data before changing a BLOB column. A smaller token can be configured with `HasMaxLength`.

Choose a stable key backed by a primary key or a unique index with non-null columns. For application-assigned numeric keys, configure `ValueGeneratedNever()`. To get the next value when adding an entity, configure a sequence in `OnModelCreating`.

```csharp
modelBuilder.HasSequence<int>("CustomerSequence", "PUB")
    .StartsAt(1)
    .IncrementsBy(1);

modelBuilder.Entity<Customer>(entity =>
{
    entity.Property(customer => customer.Id)
        .UseOpenEdgeSequence("CustomerSequence", "PUB");
    entity.Property(customer => customer.Version).IsConcurrencyToken();
});
```

Omit `HasSequence` when the sequence is managed outside migrations. `Add` and `AddAsync` fetch keys before insertion and preserve explicitly supplied non-default values. OpenEdge increments before returning the first value, so the sequence range must include the initial value minus the increment.

To track a graph without opening a connection, use `.UseOpenEdgeSequenceOnSave("CustomerSequence", "PUB")` on its numeric primary key. EF tracks missing keys and related foreign keys with temporary values. `SaveChanges` or `SaveChangesAsync` obtains permanent values from the sequence before inserting rows. Explicit keys follow EF's configured before-save behavior.

Each tracked write uses its own ODBC command. An unexpected affected-row count raises `DbUpdateConcurrencyException`. For an application-managed concurrency token, update its value on each write. Store-generated values are read back in the same transaction using the complete key. The lookup supports key parts with constant defaults configured through `HasDefaultValue`. A server-generated key that is unknown at insert time cannot be used for that lookup.

To have the provider manage a `byte[]` token on tracked writes, configure `entity.Property(customer => customer.Version).UseOpenEdgeSaveChangesVersion()`. This requires a non-null `VARBINARY(16)` column. Each `SaveChanges` insert or update binds a fresh GUID as bytes and reads the stored token back. Updates and deletes compare the original token. Values have no chronological ordering. Bulk updates, direct SQL and other writers must assign a new token themselves. When adding this column to a populated table, backfill existing rows before enforcing the non-null constraint.

### Deleting principals with unloaded dependents

OpenEdge checks foreign keys before running delete triggers. To have `SaveChanges` delete unloaded dependents, opt in on each relationship that should cascade.

```csharp
modelBuilder.Entity<Order>()
    .HasOne<Customer>()
    .WithMany()
    .HasForeignKey(order => order.CustomerId)
    .Metadata.UseOpenEdgeSaveChangesCascade(DeleteBehavior.Cascade);
```

Use `DeleteBehavior.SetNull` instead to keep the dependents when all foreign key columns are nullable. EF applies its usual client behavior to tracked entities. The provider updates the remaining rows in the same transaction, using the principal's original key and concurrency checks. Keep automatic transactions enabled or start an explicit transaction and roll it back if the save fails.

The database foreign key remains restrictive. Direct SQL and `ExecuteDelete` bypass these actions. Use separate tables with acyclic delete paths and tracked table deletes. Ownership links, stored procedure deletes and paths that revisit a table name are unsupported.

### Cascading ExecuteDelete

To delete dependent rows with `ExecuteDelete` or `ExecuteDeleteAsync`, opt in separately on each cascade relationship.

```csharp
modelBuilder.Entity<Order>()
    .HasOne<Customer>()
    .WithMany()
    .HasForeignKey(order => order.CustomerId)
    .OnDelete(DeleteBehavior.ClientCascade)
    .Metadata.UseOpenEdgeBulkDeleteCascade();
```

The provider captures the matching principal IDs, locks those rows with `SELECT ... FOR UPDATE` and checks the original query again before any writes. A change to the selected key set raises `DbUpdateConcurrencyException`. The cascade follows physical foreign keys, including derived rows in a TPT dependent. Query filters on dependents do not limit the cascade. The result counts only deleted principals. This option leaves direct SQL and the database foreign key unchanged.

The target must have a single `INTEGER` primary key. Each call supports up to 256 principals and fails before any writes if the selection is larger. Use separate tables and acyclic relationships. Choose a stable predicate because the provider evaluates it twice.

The provider starts a serializable transaction and rolls it back on failure. OpenEdge can hold table locks until that transaction finishes. An existing explicit transaction keeps its own isolation level. Use serializable isolation when concurrent changes could affect the predicate. Roll back the caller's transaction after any failure or cancellation because OpenEdge has no savepoints. Ambient transactions and `ReadUncommitted` isolation are unsupported.

### Querying a view through a mapped function

OpenEdge SQL functions return scalar values. For a parameterless table-valued function mapped with `HasDbFunction` or `ToFunction`, deploy a view with the same name, schema and result columns. The provider queries that view directly.

For a parameterized function whose arguments select rows by equality, use `HasOpenEdgeViewFilters` with one view column per argument in declaration order.

```csharp
modelBuilder.HasDbFunction(typeof(SalesContext).GetMethod(nameof(SalesContext.Inventory))!)
    .HasSchema("Sales")
    .HasName("WarehouseInventory")
    .HasOpenEdgeViewFilters("WarehouseId", "Category");
```

Here `context.Inventory(7, "Parts")` queries the `Sales.WarehouseInventory` view for rows matching both filters. The view must expose the filter columns even when the result type omits them. Use this mapping only when the view can represent all required argument combinations. Built-ins and unconfigured parameterized functions keep their call syntax. OpenEdge does not support native parameterized table-valued functions.

### Server-side GUIDs and trusted regular expressions

These two features are independent opt-ins. They require a Java-enabled OpenEdge SQL broker
and permission to create functions. Import `EntityFrameworkCore.OpenEdge.Storage` and execute
the DDL from `OpenEdgeScalarFunctions.CreateGuidSql("PUB")` or
`OpenEdgeScalarFunctions.CreateRegexSql("PUB")` once per owner, each as a separate database
command. Replace `PUB` with the owner where the function is installed. Enable only the
installed functions in `OnModelCreating`.

```csharp
modelBuilder.UseOpenEdgeGuidGeneration("PUB");
modelBuilder.UseOpenEdgeTrustedJavaRegex("PUB");
```

`Guid.NewGuid()` generates a random version 4 UUID on the server for each evaluated row.
The two-string overload `Regex.IsMatch(input, pattern)` uses Java's `Pattern` syntax and
`Matcher.find()`. Java and .NET interpret some expressions differently. Use this option
only with **trusted patterns and bounded inputs**. The server has no regex match timeout,
so pathological patterns can tie up the SQL worker. Each argument must fit in a
`VARCHAR(31995)` column.

Remove the model configuration before executing the corresponding DDL from
`OpenEdgeScalarFunctions.DropGuidSql("PUB")` or `OpenEdgeScalarFunctions.DropRegexSql("PUB")`.

### Indexed byte reads and searches

For a bounded `byte[]` property, import `EntityFrameworkCore.OpenEdge.Storage` and call
`builder.Property(row => row.Data).UseOpenEdgeByteAccess(8000)`. This sets the column's maximum
length in bytes and enables SQL translation of `row.Data.First()`, `row.Data.ElementAt(i)`
and `row.Data[i]`. The index is zero-based. Values range from 0 to 255.

Run the DDL returned by `OpenEdgeBinaryFunctions.CreateSql("PUB")` once as a single database
command, substituting the table owner for `PUB`. This requires a Java-enabled SQL broker and
permission to create a function. Use `OpenEdgeBinaryFunctions.DropSql("PUB")` to remove it.
An out-of-range index raises a database error. Only `VARBINARY` columns of up to 31,995 bytes
support this operation. Check existing data before changing a BLOB column to a bounded type.

For `row.Data.Contains(value)`, also install `OpenEdgeBinaryFunctions.CreateContainsSql("PUB")` as
a separate command and opt in with `UseOpenEdgeByteAccess(8000, enableContains: true)`.
The search treats bytes as unsigned and accepts a constant, query parameter or byte column.
Use `OpenEdgeBinaryFunctions.DropContainsSql("PUB")` to remove the search function.

### JSON mapping and tracked updates

JSON now uses EF's relational formats for `TimeOnly`, explicitly configured byte collections and enums backed by `ulong`. Enum values above `Int64.MaxValue` are serialized as signed integers with the same bits. Review older documents containing large positive enum values before upgrading. Plain `ulong` and numeric SQL storage retain the unsigned range.

The optional [NetTopologySuite package](src/EFCore.OpenEdge.NetTopologySuite/README.md) adds geometry storage, materialization and JSON serialization. It has no server-side spatial SQL translators.

For a change to one path within a mapped JSON document, the provider reads the stored CLOB by key with `SELECT ... FOR UPDATE`. It applies EF’s serialized value to that path and writes the document within the same transaction. The update still checks the configured concurrency tokens. An edit to one property preserves changes made to other properties before the read.

Keep EF’s automatic transactions enabled or start an explicit transaction when saving partial JSON changes. This support applies to tracked writes. Queries that need server-side JSON path extraction and bulk JSON updates have separate translation requirements.

### Indexing JSON documents

OpenEdge cannot index a CLOB. Indexing a JSON complex property selects a default width of `VARCHAR(255)` when no container column type is configured. The width applies to the complete serialized document, including property names and escaping. The provider rejects oversized documents before binding them to ODBC.

For longer documents, set an explicit width within the database's index key limit. Check the serialized lengths of existing rows before applying a migration.

```csharp
modelBuilder.Entity<Ticket>(entity =>
{
    var details = entity.ComplexProperty(ticket => ticket.Details).ToJson();
    details.Metadata.ComplexType.SetContainerColumnType("varchar(512)");
    entity.HasIndex(ticket => ticket.Details);
});
```

EF maps an index on a JSON member to the complete container column. It cannot accelerate a JSON path lookup or enforce uniqueness for that member. OpenEdge rejects unique member indexes. To retain CLOB storage, omit indexes on the JSON property and its members and leave the column type unset.

### Querying fields in bounded JSON documents (experimental)

OpenEdge stores JSON in a CLOB by default. The lookup function cannot accept a CLOB. For scalar path queries and queries over JSON collections, use a bounded `VARCHAR` column and install the optional Java lookup function in the table's schema. This requires a Java-enabled SQL broker and permission to create functions.

```csharp
modelBuilder.Entity<Ticket>(entity =>
{
    entity.ToTable("Tickets", "Support");
    entity.OwnsOne(ticket => ticket.Details, details =>
    {
        details.ToJson();
        details.OwnedEntityType.SetContainerColumnType("varchar(4096)");
    });
});
```

Install the function once per schema using an open database connection and the `EntityFrameworkCore.OpenEdge.Storage` namespace.

```csharp
using System.Data.Common.DbCommand command = connection.CreateCommand();
command.CommandText = OpenEdgeJsonFunctions.CreateSql("Support");
command.ExecuteNonQuery();
```

**Upgrading an existing installation** requires replacing the provider’s earlier `EF_JSON_TOKEN` in each affected schema before running collection queries, nested aggregates or path checks. Verify that the installed definition belongs to this provider before removing it. Generate the removal command with `OpenEdgeJsonFunctions.DropSql("Support")`, execute it, then run the creation command above with the same schema. Application queries never install or replace the function.

Run this check in each schema, replacing `Support` with the schema name. Expect `2`, `110`, `11`, `13` and `12`, in that order. A `0` indicates an unsupported operation. An older definition can silently return an empty result for collection or path queries. For nested sums and distinct counts of projected JSON collections, the provider forces a numeric conversion error on an unsupported operation. If generated SQL contains `UPGRADE_EF_JSON_TOKEN_FOR_` and gives a conversion error, check the installed version with this query.

```sql
SELECT "Support"."EF_JSON_TOKEN"('[2,null,2]', '@A/0'),
       "Support"."EF_JSON_TOKEN"('[{},{}]', '^'),
       "Support"."EF_JSON_TOKEN"('{"k":null}', '+/Pk'),
       "Support"."EF_JSON_TOKEN"('[{"a":[{"n":1},{"n":3}]}]', '$MX:0:2/a/n'),
       "Support"."EF_JSON_TOKEN"('[{"a":[]},{},{"a":null}]', '^C:0/a')
FROM SYSPROGRESS.SYSCALCTABLE
```

Sorted pages of `int` and `int?` arrays use one-based ranks, with nulls first in ascending order and ties resolved by array position. Simple integer comparisons can filter the values before paging.

For two unfiltered JSON arrays, `shipment.Packages.Sum(p => p.Costs.Max(c => c.Amount))` and the equivalent `Min` expression scan the document once. The field may be a signed 32-bit or 64-bit integer, including a nullable integer. Empty arrays and missing or null amounts contribute nothing to the sum.

`shipment.Containers.Select(c => c.Lines).Distinct().Count()` compares only the projected JSON collections. Missing and null projections count as one distinct value. An empty array is a separate value. An absent or empty outer array has a count of zero.

For `Distinct()` on an unfiltered array of JSON objects, the provider keeps the first occurrence of each value. Comparison includes all stored fields, ignores object key order and whitespace outside strings, and preserves nested array order. Missing fields differ from explicit JSON nulls.

`EF.Functions.JsonPathExists(document, "$.Lines[0].Price")` checks for a path even when its value is JSON null. Use bounded JSON or string columns and constant paths with property names, double-quoted keys or zero-based array indices. Wildcards and filters are unsupported.

The provider can then translate scalar filters such as `context.Tickets.Where(t => t.Details.Priority == 7)`. For collections of objects stored in bounded JSON columns, it can also translate filtered counts and `SelectMany`. The function accepts `#` for the root array length and `#/Lines` for the length of the array at `/Lines`. A missing, null or non-array target has length zero.

For a primitive collection, set a maximum length on the serialized column, for example `modelBuilder.Entity<Ticket>().PrimitiveCollection(t => t.Tags).HasMaxLength(4096)`. The same function supports server-side filters and `SelectMany` over arrays using the standard mappings for `short`, `int`, `long`, `decimal`, `bool`, `Guid`, `string`, `DateOnly` and `DateTime`, including nullable elements. Decimal comparisons use the element’s precision and scale, which default to `decimal(18,2)`. For more fractional digits, configure the element with `.ElementType(e => e.HasPrecision(24, 6))`. String indexing decodes JSON escapes and preserves commas inside a value. Direct `int` and `bool` membership and indexing continue to work without the Java function.

The OpenEdge driver rejects parameter markers in comparisons against an element of a correlated JSON array. For these comparisons the provider uses EF's mapped SQL literals and bypasses command caching. Treat captured SQL as sensitive because it can include the comparison value.

Choose the column size for the largest encoded document, up to `OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH` (31,994). Check existing data and plan the migration before changing a CLOB. The lookup treats missing properties, JSON null, malformed input and paths or documents deeper than 128 levels as SQL NULL. General collection composition remains incomplete.

**Raw SQL and nullable inputs**. Passing SQL NULL directly to `EF_JSON_TOKEN` can terminate the OpenEdge SQL worker during a multirow read, before Java receives the arguments. The provider guards nullable inputs automatically. In raw SQL, use `CASE` to return the missing marker and `COALESCE` to keep both arguments non-null even if the database evaluates the function early. Match the casts to the input column widths so OpenEdge preserves the full values.

```sql
CASE WHEN "Doc" IS NULL OR "Path" IS NULL THEN '0'
     ELSE "Support"."EF_JSON_TOKEN"(
         COALESCE("Doc", CAST('null' AS VARCHAR(1024))),
         COALESCE("Path", CAST('' AS VARCHAR(1024))))
END
```

Test queries on a disposable database before deployment. During development, some grouped and correlated SQL queries involving Java functions caused an OpenEdge 12.8 SQL worker to exit. The provider translates supported grouping patterns using primary keys. More complex shapes can still fail. The JSON integration tests also require a Java-enabled broker and permission to create and drop functions.

### Partial updates of bounded JSON documents (experimental)

`ExecuteUpdate` can change individual members of a JSON **complex property** stored in a bounded `VARCHAR`. Configure the width for the complete encoded document, up to 31,994 UTF-8 bytes. Partial updates of CLOB documents and owned JSON entities are unsupported.

```csharp
modelBuilder.Entity<Ticket>(entity =>
{
    entity.ToTable("Tickets", "Support");
    var details = entity.ComplexProperty(ticket => ticket.Details).ToJson();
    details.Metadata.ComplexType.SetContainerColumnType("varchar(4096)");
});
```

Install `EF_JSON_TOKEN` as described above for reads from JSON fields. Install `EF_JSON_SET` once in the same schema using a separate command on a Java-enabled SQL broker with permission to create functions. To replace a previous version, verify that the function belongs to this provider, execute the command generated by `OpenEdgeJsonUpdateFunctions.DropSql("Support")`, then run the following command.

```csharp
using System.Data.Common.DbCommand command = connection.CreateCommand();
command.CommandText = OpenEdgeJsonUpdateFunctions.CreateSql("Support");
command.ExecuteNonQuery();
```

Verify installation by checking that this query returns `{"v":-2}`. Never pass SQL NULL directly to the Java function. The provider guards every nullable input.

```sql
SELECT "Support"."EF_JSON_SET"('{"v":1}', '/Pv', 'N', '-2', 1024)
FROM SYSPROGRESS.SYSCALCTABLE
```

```csharp
await context.Tickets.Where(ticket => ticket.Id == ticketId)
    .ExecuteUpdateAsync(setters => setters.SetProperty(ticket => ticket.Details.Priority, priority));
```

Use fixed member names and constant, zero-based array indices. A missing final property is added to its parent object. SQL NULL documents, absent parents and out-of-range array elements stay unchanged. Assigning a null value writes JSON null. Malformed input and results exceeding the mapped width fail the update. Documents may be nested up to 128 levels.

One assignment can read from the original row, including another JSON field. Up to 18 independent paths in the same column can be updated together using constants or parameters. EF serializes each parameter as a JSON value and binds it separately from the Java call. A single function call locates all target paths, preserving the original text of unrelated fields.

### Shared keys for insert procedures

When a table-per-concrete-type hierarchy uses numeric keys generated by insert procedures, configure the root key with `modelBuilder.Entity<Parent>().Property(row => row.Id).UseOpenEdgeSharedProcedureKey()`. EF assigns a temporary key before saving. Each concrete type must map an insert procedure that returns the permanent key in an output parameter or result column.

All procedures must draw from **one shared allocator**, such as the same OpenEdge sequence. The provider validates the key mappings. It cannot verify the allocator inside the procedure bodies. Separate counters can produce duplicate keys across tables.

### Stored procedure row counts

For an update or delete mapped with `HasRowsAffectedReturnValue()`, declare an **`OUT INTEGER` parameter last** in the OpenEdge procedure. For example, a procedure with two inputs could declare `(IN pId INTEGER, IN pName VARCHAR(255), OUT pCount INTEGER)`. Assign the affected row count to `pCount` after executing the statement. EF uses this output to detect concurrency conflicts.

OpenEdge binds procedure parameters by position. The provider maps this return value to the final output parameter when it builds the model. Explicit `HasRowsAffectedParameter()` and `HasRowsAffectedResultColumn()` mappings keep their declared positions.

### Computed integer columns

On a new table, `HasComputedColumnSql("\"Quantity\" * \"Price\"", stored: true)` creates a stored integer column. The provider installs a pair of SQL triggers to recalculate it before each insert or update. The same calculation runs for direct SQL writes. This requires a Java-enabled OpenEdge SQL broker with permission to create triggers.

Expressions can add, subtract or multiply two operands. Each operand must be a required, non-computed integer column or a signed 32-bit integer literal. The calculation uses checked arithmetic. A constant integer column uses a default and check constraint and does not require Java.

When only one column uses the generated triggers, a migration can drop the column or convert it to ordinary storage while retaining its values. The migration identifies the trigger pair from the source model and removes it by name. If you replaced either trigger outside EF, review the generated script before applying it.

OpenEdge passes column positions to these triggers. Recreate them when a migration changes column order, types or expressions. Adding computed expressions to existing tables and virtual computed columns require a separate migration strategy. Writes through the ABL runtime do not go through SQL triggers.

### Creating and evolving a schema

Start the physical database and its SQL broker with the OpenEdge administration tools. Grant the application access to the appropriate owner and catalog objects. Use one of the following approaches.

* For an empty schema without migrations, call `await context.Database.EnsureCreatedAsync()`. This creates tables only when the mapped owners have no user tables.
* For a versioned schema, add EF migrations and call `await context.Database.MigrateAsync()` or use `dotnet ef database update`. The provider manages the history table and locks it during migrations.
* For a reviewed deployment, generate a script between specific migration versions. Run the script with autocommit disabled in a client that supports `COMMIT`. Conditional DDL scripts (`--idempotent`) are unsupported.

Migrations can create and drop tables, indexes and sequences, adjust sequences, and apply seed data. OpenEdge renames tables, columns and indexes in place. Table and column comments use the OpenEdge `PRO_DESCRIPTION` attribute. Migrations can also change nullability and defaults, widen character and binary columns, and promote `INTEGER` columns to `BIGINT` in place.

For `CHAR` and `VARCHAR` columns, use `.UseCollation("I")` for case-insensitive comparisons. `.UseCollation("S")` or removing the setting restores the SQL case-sensitive default. Migrations change the `PRO_CASE_SENSITIVE` field attribute and retain the database collation. OpenEdge restricts sensitivity changes on indexed columns. Review dependent indexes before applying the migration.

Scaffolding reads `PUB."_File"` and `PUB."_Field"` to identify case-insensitive text columns. If the account lacks permission to read these tables, scaffolding logs a warning and omits the case sensitivity setting. Check the generated model before using it to create a new schema.

OpenEdge protects a table's default index against removal. Review changes that drop an index or its owning constraint. Narrowing columns, other type conversions and owner changes require explicit data migration. Use one statement per `migrationBuilder.Sql` call.

To rename tables without changing their primary key names, new models can opt in to a convention that uses the EF entity name. Import `EntityFrameworkCore.OpenEdge.Metadata.Conventions` and register the convention on your context.

```csharp
protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
{
    base.ConfigureConventions(configurationBuilder);
    configurationBuilder.Conventions.Add(_ => new OpenEdgeStablePrimaryKeyNameConvention());
    configurationBuilder.Conventions.Add(_ => new OpenEdgeStableDumpNameConvention());
}
```

The two conventions are independent. Keep the entity name stable when changing its table mapping. For an existing database, pin the current constraint names with `.HasName(...)` before enabling the primary key convention and review the generated migration. Explicit names, shared tables, inheritance and split mappings retain their existing configuration. Changing the key itself can still require dropping a protected index.

OpenEdge retains a table's dump name on rename. The dump name convention lets a new entity reuse the old table name by setting `PRO_DUMP_NAME` at creation. It uses `EF` followed by 30 hexadecimal digits derived from the mapped owner and full entity name. Existing dump names stay unchanged. Check that backup and restore scripts use the assigned dump names.

When an index or primary key is added to an existing conventionally sized `VARCHAR`, migrations keep the column's width. OpenEdge limits the total size of each stored index entry. Check existing data and set explicit lengths with `HasMaxLength` when designing keys, especially composite keys. See Progress's [table and index limits](https://docs.progress.com/bundle/openedge-database-management/page/Table-and-index-limits.html) for block-size restrictions.

### OpenEdge considerations

* OpenEdge schemas are owners. `EnsureSchema` does not provision a database user. Creating and deleting physical databases is outside the provider.
* Required relationships default to client-side cascade delete. Load the affected dependents, delete them explicitly or configure `UseOpenEdgeSaveChangesCascade`. Native database cascades, filtered indexes and savepoints are unsupported. Roll back the transaction after a failed save.
* The default `decimal` mapping uses precision 18 and scale 2. Specify `HasPrecision` for other values. OpenEdge `tinyint` is signed, so it maps to `sbyte`. The default store type for `byte` is `smallint`. Review existing `tinyint` properties when upgrading.
* `Guid` uses `varchar(36)`. `DateOnly`, `TimeOnly` and `DateTime` use `date`, `time` and `timestamp`. `DateTimeOffset` uses `timestamp with time zone`. Time of day has whole-second precision and timestamps have millisecond precision.
* For 100-nanosecond precision, configure `TimeOnly` and `TimeSpan` properties with `.HasConversion<long>()` to store ticks in `BIGINT`. This also supports negative durations and intervals longer than a day.
* For a `DateTimeOffset` property that must retain all seven fractional digits, use `.HasConversion<OpenEdgeDateTimeOffsetConverter>()` from `EntityFrameworkCore.OpenEdge.Storage`. This uses `VARCHAR(32)` and stores the UTC clock followed by the signed offset in minutes. For example, `2025-01-01 03:04:05:1234567Z+090` represents 04:34:05.1234567 at UTC+01:30. EF scalar comparisons use the UTC digits. Native timestamp arithmetic still has millisecond precision. Migrate existing data explicitly before switching column formats.
* The driver requires literals for paging and captured values in the select list. These values can appear in SQL logs. Avoid projecting sensitive constants.
* Review scaffolded keys and relationships before enabling writes. ABL extent columns are exposed as strings. Views and tables without a usable key can be queried as keyless entities.

See the [OpenEdge SQL Reference](https://docs.progress.com/bundle/openedge-sql-reference-128/) for database syntax and restrictions.

## Legacy 1.x Line (netstandard2.0 / EF Core 2.1)

The original **1.x** versions target **netstandard 2.0** and EF Core 2.1.  
They remain on NuGet for applications that cannot yet migrate to .NET 11.

| Package | Framework | EF Core | Install |
|---------|-----------|---------|---------|
| **1.0.11** (latest stable) | netstandard2.0 | 2.1.x | `dotnet add package EntityFrameworkCore.OpenEdge --version 1.0.11` |
| 1.0.12-rc3 | netstandard2.0 | 2.1.x | `dotnet add package EntityFrameworkCore.OpenEdge --version 1.0.12-rc3` |

The 1.x branch is **feature-frozen**. New development happens in the 11.x line.

## Contributing & Development

We welcome pull requests — especially **back-ports to older EF Core branches** and **additional translator implementations**.

* **Testing requirements** — Run the regression tests and the relevant [EF Core specification suites](test/EFCore.OpenEdge.SpecificationTests/README.md). The specification project tracks outstanding conformance failures separately.
* **Bug reports:** Please include a runnable repro or failing test where possible.

For a deeper dive into the architecture (query / update pipelines, type mapping, etc.) browse the source under `src/EFCore.OpenEdge`.

### Running tests

With the .NET 11 SDK, run the type mapping and SQL translation tests without a database.

```bash
dotnet test EFCore.OpenEdge.sln -c Release --filter "FullyQualifiedName~.Unit."
```

For the provider regression suite, use a **disposable OpenEdge database**. The suite clears and reseeds `PUB.*_TEST_PROVIDER` tables. It also creates and drops tables, indexes and sequences. Use a database account with DDL permissions and access to the SQL catalog. Copy `test/EFCore.OpenEdge.FunctionalTests/appsettings.example.json` to `appsettings.json` in the same directory and set `ConnectionStrings:OpenEdgeConnection` to the test database's ODBC connection string.

```bash
dotnet test EFCore.OpenEdge.sln -c Release
```

The test process must match the ODBC driver architecture. On Windows with a 32-bit driver, install the x86 .NET 11 runtime and add `--arch x86` to the command.

The [EF Core 11 specification project](test/EFCore.OpenEdge.SpecificationTests/README.md) is a separate test run. It uses a fresh, local OpenEdge database and does not read the regression suite's connection string. A passing solution run alone does not establish EF Core conformance.

## License

Apache-2.0 – see [LICENSE](LICENSE).
