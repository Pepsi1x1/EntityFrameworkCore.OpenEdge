# Saving changes to OpenEdge

`SaveChanges` and `SaveChangesAsync` use one SQL statement per tracked insert, update or delete. EF Core tracks the entity state and supplies the columns, original values and new values for each statement.

## SQL and parameters

`OpenEdgeUpdateSqlGenerator` uses EF Core's relational SQL helpers to delimit identifiers and render ODBC placeholders. For example, a change to an email address used as a concurrency token can produce the following SQL.

```sql
UPDATE "PUB"."Customers" SET "Email" = ?, "Name" = ?
WHERE "Id" = ? AND "Email" = ?
```

`OpenEdgeModificationCommandBatch` binds the new email, new name, key and original email in that order. If the original email was null, the predicate becomes `"Email" IS NULL` and the command has three parameters. The batch also binds insert values through the mapped ODBC types.

## Concurrency

OpenEdge reports the affected row count through the ODBC reader. Each tracked write must affect exactly one row. A missing row or a stale concurrency token triggers EF Core's usual `DbUpdateConcurrencyException` handling, including the affected entries and save interceptors.

## Store-generated values

OpenEdge SQL has no `RETURNING` clause. When a non-key column is store-generated, the batch requests a transaction and reads the generated columns by key after the write. EF Core then propagates those values to the tracked entity. This works for `ROWID` mapped as a generated, non-key column.

Supply the full primary key before inserting. A generated key cannot safely identify the new row for a second query, so the provider rejects that configuration before the write. For a sequence-backed numeric key, configure `Property(customer => customer.Id).UseOpenEdgeSequence("CustomerSequence", "PUB")`. The provider requests the next value on `Add` or `AddAsync` using `SELECT "PUB"."CustomerSequence".NEXTVAL FROM SYSPROGRESS.SYSCALCTABLE`.
