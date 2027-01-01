# Saving changes to OpenEdge

`SaveChanges` and `SaveChangesAsync` use a separate ODBC command for each tracked insert, update or delete. EF Core tracks the entity state and supplies the columns, original values and new values for each statement.

## SQL and parameters

`OpenEdgeUpdateSqlGenerator` uses EF Core's relational SQL helpers to delimit identifiers and render ODBC placeholders. For example, a change to an email address used as a concurrency token can produce the following SQL.

```sql
UPDATE "PUB"."Customers" SET "Email" = ?, "Name" = ?
WHERE "Id" = ? AND "Email" = ?
```

`OpenEdgeModificationCommandBatch` binds the new email, new name, key and original email in that order. If the original email was null, the predicate becomes `"Email" IS NULL` and the command has three parameters. The batch also binds insert values through the mapped ODBC types.

## Concurrency

OpenEdge reports the affected row count through the ODBC reader. Each tracked write must affect exactly one row. A missing row or a stale concurrency token triggers EF Core's usual `DbUpdateConcurrencyException` handling, including the affected entries and save interceptors.

## Referential actions

`UseOpenEdgeSaveChangesCascade` opts one relationship into set-based actions for dependents outside the change tracker. A tracked principal delete builds a plan from the mapped foreign key constraints. Each child command matches the foreign key columns against the stored principal key using a correlated `EXISTS`. The innermost query repeats the original delete predicate, including its concurrency conditions and parameter order. This also handles composite and alternate keys whose values are absent from a detached principal.

The batch applies descendant actions before deleting their parents. It requests a transaction even for a single tracked delete, rejects execution without one and preserves the final principal row-count check. Direct SQL keeps the original restrictive constraint. These actions apply only to acyclic paths of separate tables and do not run for bulk deletes or stored procedures.

## Store-generated values

OpenEdge SQL has no `RETURNING` clause. When a non-key column is store-generated, the batch requests a transaction and reads the generated columns by key after the write. EF Core then propagates those values to the tracked entity. This works for `ROWID` mapped as a generated, non-key column.

The provider needs the full primary key before inserting. When a key part has a constant default, the database supplies the value during the insert and the lookup uses the mapped default. SQL expressions and computed keys cannot safely identify the new row for a second query, so the provider rejects those generated keys before the write.

For a sequence-backed numeric key, configure `Property(customer => customer.Id).UseOpenEdgeSequence("CustomerSequence", "PUB")`. By default, the provider requests a missing key on `Add` or `AddAsync` using `SELECT "PUB"."CustomerSequence".NEXTVAL FROM SYSPROGRESS.SYSCALCTABLE`. Supplied keys are preserved.

Use `UseOpenEdgeSequenceOnSave` on a numeric primary key to defer the sequence request until `SaveChanges` or `SaveChangesAsync`. EF tracks new entities and their dependents with temporary values. The provider obtains each missing key before constructing insert commands, then lets EF propagate the permanent value to dependent rows. Explicit permanent keys are preserved by default.

Both sequence options defer key allocation when the model sets a special before-save behavior. With `PropertySaveBehavior.Ignore`, the provider replaces supplied keys as well as temporary ones. With `PropertySaveBehavior.Throw`, EF rejects supplied keys before the provider requests sequence values.
