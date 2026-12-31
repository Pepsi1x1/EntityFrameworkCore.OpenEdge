# Translating LINQ to OpenEdge SQL

The provider uses EF Core 11’s relational query pipeline. EF constructs the SQL expression tree, expands parameters and applies null semantics. OpenEdge customizations then handle the SQL dialect and the ODBC driver’s binding and read conventions.

## Member and method translation

`OpenEdgeMemberTranslatorProvider` and `OpenEdgeMethodCallTranslatorProvider` register the OpenEdge translators alongside EF’s standard relational translators. `OpenEdgeSqlTranslatingExpressionVisitor` handles expressions EF processes before those translators, including array length, non-aggregate string joins, and `Math.Min` and `Math.Max`.

- String operations include length, case conversion, trimming, replacement, searching and slicing. `LOCATE` and `SUBSTRING` use one-based positions. The translators adjust offsets for .NET’s zero-based indexes.
- `Contains`, `StartsWith` and `EndsWith` treat literal wildcard characters as text. Use `EF.Functions.Like` when SQL pattern matching is intended.
- Date and time components use functions such as `DAYOFMONTH` and `HOUR`. The ODBC driver returns several components as small integers, so the provider casts them to the expected CLR width. Sunday maps to zero for `DayOfWeek`.
- Numeric methods include absolute value, sign, ceiling, floor, powers, square roots and trigonometry. Integer division casts OpenEdge’s decimal quotient back to the integer type. Integer remainder uses `MOD`.
- Date arithmetic uses `TIMESTAMPADD`. Converting a `DateOnly` and `TimeOnly` into a timestamp uses the elapsed time since midnight. Timestamp differences use `TIMESTAMPDIFF`. `TimeOfDay` uses a millisecond duration because reading an ODBC `TIME` loses its fractional seconds.
- OpenEdge uses a historical calendar for early years. The provider counts completed Gregorian leap years for `DayNumber` and `DayOfWeek` to handle values such as `DateOnly.MinValue`.
- `DateTimeOffset` components use the local timestamp on the stored offset. UTC conversions extract the offset with `TO_CHAR` before applying it. `LocalDateTime` uses the database server’s current offset, which may differ from the application or a historical daylight saving offset.
- Numeric conversion and parsing use the database’s cast rules. Culture-specific string representations and conversions outside a type’s range can differ from CLR conversions.
- Literal regular expressions and literal prefixes anchored with `^` use `LIKE`. General regular expressions and expressions stored in a column have no native SQL translation.

## Processing parameters and predicates

`OpenEdgeParameterBasedSqlProcessor` runs after EF’s standard parameter processing. It traverses nested selects before their parent queries.

OpenEdge requires literal integers for `OFFSET` and `FETCH`. The processor reads current values through `ParametersCacheDecorator.GetAndDisableCaching()` so later executions cannot reuse a command with a previous page’s values. Boolean parameters in comparisons use the same mechanism.

OpenEdge also rejects positional placeholders in the `SELECT` list. The processor turns captured values used there into typed EF constants and disables command caching for that execution. EF’s type mappings quote and escape the literals. These values are visible in generated SQL and command logs. Parameters in ordinary filters remain bound.

SQL distinguishes a BIT value from a predicate. The processor makes the distinction where the SQL context is known, including `WHERE`, `HAVING`, logical operands and searched `CASE` tests. Ordering by a BIT column leaves the column itself as the sort key. A property with a configured value converter retains the converter’s storage representation.

OpenEdge SQL lacks integer bitwise operators. Bitwise and enum expressions use signed `MOD` and `CASE` to compute the selected bits. An AND with a constant mask visits only the bits set in the mask. Operations between two columns can generate much longer SQL, especially for 64-bit integers.

## Generating the command

`OpenEdgeSqlGenerator` renders the processed tree. EF tracks distinct parameter names. `OpenEdgeSqlGenerationHelper` emits a positional `?` for the driver. Every occurrence needs a binding, even if two expressions refer to the same captured variable.

For example, this query uses the same value in two comparisons.

```csharp
int threshold = 20;
IQueryable<int> query = context.Customers
    .Where(customer => customer.Age > threshold && customer.Id != threshold)
    .OrderBy(customer => customer.Id)
    .Skip(5)
    .Take(10)
    .Select(customer => customer.Id);
```

The resulting SQL has two bound parameters, each with value 20.

```sql
SELECT "c"."Id"
FROM "PUB"."CUSTOMERS_TEST_PROVIDER" AS "c"
WHERE "c"."Age" > ? AND "c"."Id" <> ?
ORDER BY "c"."Id"
OFFSET 5 ROWS FETCH NEXT 10 ROWS ONLY
```

A limit without an offset uses `FETCH FIRST`. Boolean projections use an integer-valued `CASE` so the ODBC reader can consume them. A nullable BIT column preserves its null value. OpenEdge requires a source for scalar queries, so the generator uses the single row in `SYSPROGRESS.SYSCALCTABLE`. For a projected `EXISTS` or subquery-based `IN`, the generator puts the predicate in a `WHERE` clause and counts the matching row to avoid the database’s restrictions on subqueries in `CASE WHEN`.

`Count()` casts OpenEdge’s 64-bit result to `INT` for EF’s 32-bit reader. `LongCount()` preserves the 64-bit result. Integral `Sum()` casts the database's decimal result to the integer width EF expects.

`ExecuteUpdate()` and `ExecuteDelete()` use EF's relational command generation. OpenEdge forbids aliases on the table being modified, so the provider qualifies references to that table by name and keeps aliases on subqueries.

## Tests

The offline tests under `Unit/Query` check generated SQL and parameter order without opening a connection. The integration tests under `Query` execute expressions against OpenEdge and verify the values read through ODBC. `EFCore.OpenEdge.SpecificationTests/Query/Translations` runs the upstream EF Core basic types cases against a disposable OpenEdge schema. Seed and reference data use millisecond timestamp precision and whole-second ODBC time precision. Tests requiring finer fractions remain visible in the suite.
