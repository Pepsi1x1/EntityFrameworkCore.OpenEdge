# EF Core specification tests for OpenEdge

This project runs Microsoft’s EF Core 11.0.1 relational and core test bases through the OpenEdge provider. It is a separate conformance run from the provider regression tests in `EFCore.OpenEdge.sln`. It currently has failing cases. The compliance test checks for missing derived test classes and does not exclude unsupported suites.

## Prepare the database

**Use a disposable local database with no other clients.** These tests create, alter, populate and drop database objects. Some upstream tests issue raw SQL or specify their own schema. Discard the database after testing.

1. Install the .NET 11 SDK, an OpenEdge SQL broker and a matching OpenEdge ODBC driver. For a 32-bit driver on Windows, install the x86 .NET 11 runtime.
2. Create a new database from [OpenEdge’s UTF-8 template](https://docs.progress.com/bundle/openedge-oracle-dataserver-128/page/Creating-an-empty-OpenEdge-database.html) in `$DLC/prolang/utf/empty`. The default Western European template cannot preserve all the Unicode seed values. Choose a name beginning with `efspec` and bind the SQL broker to loopback.
3. Set `OPENEDGE_SPEC_CONNECTION_STRING` in the test process environment. Use an account with access to the catalogs and permission to create tables, constraints, indexes, views and sequences. Supply credentials through your local environment, outside the repository.
4. For the two cases that read from one database and save to another, set `OPENEDGE_SPEC_SECONDARY_CONNECTION_STRING` to a second disposable local OpenEdge database. Use a different catalog name beginning with `efspec` and a different loopback broker port. Reserve both catalogs for that worker while these tests run. The interceptor cases and other suites need only the primary connection.

The stored procedure and JSON query tests compile Java code using OpenEdge SQL. The test user needs permission to create and drop procedures and functions. Before starting the broker, set its Java paths to match the JDK configured for your OpenEdge installation. This example assumes `DLC` and `JAVA_HOME` are set in the broker's PowerShell session.

```powershell
$env:PROSQL_JAVACPATH = "$env:JAVA_HOME\bin\javac.exe"
$env:PROSQL_JVMPATH = "$env:JAVA_HOME\bin\server\jvm.dll"
$env:CLASSPATH = "$env:DLC\java\openedge.jar;$env:DLC\java\prosp.jar"
$env:PATH = "$env:JAVA_HOME\bin\server;$env:JAVA_HOME\bin;$env:PATH"
```

For a broker listening on port 43471 that accepts your local Windows login, run the following from the repository root in PowerShell.

```powershell
$env:OPENEDGE_SPEC_CONNECTION_STRING = "Driver={Progress OpenEdge 12.2 Driver};HOST=127.0.0.1;PORT=43471;Database=efspec11;UID=$env:USERNAME;PWD=;DIL=1;"
$project = "test/EFCore.OpenEdge.SpecificationTests"
dotnet build $project -c Release --arch x86 -warnaserror
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
$runner = "$project/bin/Release/net11.0/win-x86/EFCore.OpenEdge.SpecificationTests.exe"
New-Item -ItemType Directory -Force -Path "$project/TestResults" | Out-Null
& $runner -noColor -result-xml "$project/TestResults/specifications.xml"
```

Change the architecture and output path together if you use a different driver. The direct xUnit runner reports failures via its exit code. For a focused run, append `-class '*LoadOpenEdgeTest'` or `-method '*ClassName.MethodName'`. The test project also supports `dotnet test $project -c Release --arch x86`.

## How the fixtures work

- The store checks the OpenEdge driver, loopback address, port and database name before connecting. It checks the connected catalog before selecting an owner or resetting a store.
- Shared stores derive an SQL owner from the fixture's store name. Non-shared stores use a fresh owner. Cleanup orders foreign keys before dropping tables. Test execution is serial because DDL and sequences operate on a single database.
- A test-only convention assigns OpenEdge sequences in `PUB` to generated integral keys that would otherwise rely on identity readback. It preserves configured generators and defaults. Applications should configure their own sequences.
- The data-type fixtures use ticks where the specification needs subsecond precision. The LINQ translation fixtures exercise native mappings. Shared query stores select a single query by default. The splitting tests also exercise split and unconfigured queries.

## Interpreting failures

Run `-class '*RelationalComplianceOpenEdgeTest'` to see which EF test bases lack adapters. Missing test bases, inherited upstream skips, setup failures, failed assertions and unsupported SQL are distinct results. A fixture error can fail every case in a class before its query runs.

The Northwind procedure fixtures install Java procedures in their test schema. The JSON query fixture installs `EF_JSON_TOKEN` and uses bounded `VARCHAR` columns for its documents. The general UDF fixture does not install the full set of scalar and table-valued functions. Physical database creation and deletion require OpenEdge administration tools. Other open areas include database cascades, generated-key readback, JSON collection queries and window functions.

The 28 [stored-procedure update scenarios](https://github.com/dotnet/efcore/blob/v11.0.1/test/EFCore.Relational.Specification.Tests/Update/StoredProcedureUpdateTestBase.cs) run in both sync and async modes. Microsoft gives the public theories and their protected helpers the same names. xUnit looks up test methods by name, so the adapter exposes one theory with 56 named rows. Each row calls the corresponding EF override and runs the base class setup and cleanup. The xUnit1024 exception in `Update/StoredProcedureUpdateOpenEdgeTest.cs` covers only those required overrides. No test base is excluded from the compliance check.

The [JSON seed cases](https://github.com/dotnet/efcore/blob/v11.0.1/test/EFCore.Sqlite.FunctionalTests/Query/JsonQuerySqliteTest.cs) and [historical migration snapshots](https://github.com/dotnet/efcore/blob/v11.0.1/test/EFCore.Sqlite.FunctionalTests/Migrations/MigrationsInfrastructureSqliteTest.cs) are adapted from EF Core 11.0.1 for OpenEdge. The upstream license is included in [EFCore-LICENSE.txt](EFCore-LICENSE.txt).
