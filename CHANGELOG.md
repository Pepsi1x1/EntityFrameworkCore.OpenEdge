# Changelog

All notable changes to this project will be documented in this file.

## [Unreleased]

### Added
- Added provider options for existing ODBC connections, command timeouts and migration history.
- Added schema creation, migrations, sequence-generated keys, seed operations and transaction-scoped migration locks.
- Added set-based updates and deletes, scalar subqueries, date and time arithmetic, mathematical functions and escaped string matching.
- Added catalog-based scaffolding for views, composite keys, relationships, ordered indexes and sequences.

### Changed
- Updated the provider and tests to EF Core 11.0.1 and .NET 11. Applications using the 11.x provider must target .NET 11 or later.
- Mapped signed OpenEdge `tinyint` to `sbyte` and used `smallint` for the full CLR `byte` range.

### Fixed
- Preserved schema-specific models and ODBC type mappings, including timestamps, decimal facets, GUIDs and binary literals.
- Checked affected rows for tracked writes, detected stale concurrency tokens and read back generated non-key values.
- Kept parameter names distinct during query translation and bound repeated values in ODBC placeholder order.
- Fixed an invalid cast when reading `Count()` over ODBC while preserving 64-bit results for `LongCount()`.

## [V9.0.7] - 09-19-2025

### Fixed
- Fixed inline fetch/offset statements being cached incorrectly

### Added
- Extended support for datetimezone type

## [V9.0.6] - 08-21-2025

### Fixed
- Fixed issue with boolean comparison not being translated correctly in some cases

### Added
- Added support for DateOnly type in queries

## [V9.0.4] - 08-07-2025

### Fixed

- Fixed issue with OFFSET/FETCH parameters not being inlined correctly in complex queries
- Added support for nested queries with Skip/Take

### Changed

- Commented out functionality for casting COUNT in generated queries to INT
