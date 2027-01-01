using System;
using System.Collections.Generic;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>OpenEdge SQL functions used by the EF relational function model.</summary>
internal static class OpenEdgeUdfDefinitions
{
    internal static IEnumerable<string> Create(string owner)
    {
        // The owner appears in both SQL identifiers and Java string literals. The
        // test store generates a fixed prefix followed by twenty hexadecimal digits.
        if (owner.Length != 27 || !owner.StartsWith("EFSPEC_", StringComparison.Ordinal)
            || owner.AsSpan(7).ContainsAnyExcept("0123456789ABCDEF"))
        {
            throw new ArgumentException("Unexpected test schema.", nameof(owner));
        }

        yield return $$"""
            CREATE FUNCTION "{{owner}}"."CustomerOrderCount" (cid INTEGER)
            RETURN INTEGER
            BEGIN
            SQLCursor orders = new SQLCursor("SELECT CAST(COUNT(*) AS INTEGER) FROM {{owner}}.Orders WHERE CustomerId = ?");
            orders.setParam(1, cid);
            orders.open();
            try {
                orders.fetch();
                return (Integer)orders.getValue(1, INTEGER);
            } finally {
                orders.close();
            }
            END
            """;

        yield return $$"""
            CREATE FUNCTION "{{owner}}"."IsTopCustomer" (cid INTEGER)
            RETURN INTEGER
            BEGIN
            SQLCursor orders = new SQLCursor("SELECT CustomerId FROM {{owner}}.Orders GROUP BY CustomerId ORDER BY COUNT(*) DESC, CustomerId");
            orders.open();
            try {
                orders.fetch();
                if (orders.found() && orders.getValue(1, INTEGER).equals(cid)) {
                    return 1;
                }
                return 0;
            } finally {
                orders.close();
            }
            END
            """;

        yield return $$"""
            CREATE FUNCTION "{{owner}}"."MostOrdersAfter" (afterDate TIMESTAMP)
            RETURN INTEGER
            BEGIN
            SQLCursor orders = new SQLCursor("SELECT CustomerId FROM {{owner}}.Orders WHERE OrderDate > ? GROUP BY CustomerId ORDER BY COUNT(*) DESC, CustomerId");
            orders.setParam(1, afterDate);
            orders.open();
            try {
                orders.fetch();
                if (orders.found()) {
                    return (Integer)orders.getValue(1, INTEGER);
                }
                return 0;
            } finally {
                orders.close();
            }
            END
            """;

        yield return $$"""
            CREATE FUNCTION "{{owner}}"."GetReportingPeriodStartDate" (periodId INTEGER)
            RETURN TIMESTAMP
            BEGIN
            int firstMonth = 1 + 3 * periodId;
            String month = String.format(java.util.Locale.ROOT, "%02d", firstMonth);
            return java.sql.Timestamp.valueOf("2000-" + month + "-01 00:00:00");
            END
            """;

        yield return $$"""
            CREATE FUNCTION "{{owner}}"."StarValue" (stars INTEGER, numberVal INTEGER)
            RETURN VARCHAR(255)
            BEGIN
            return "*".repeat(stars) + numberVal;
            END
            """;
        yield return $$"""
            CREATE FUNCTION "{{owner}}"."DollarValue" (dollars INTEGER, textVal VARCHAR(255))
            RETURN VARCHAR(512)
            BEGIN
            return "$".repeat(dollars) + textVal;
            END
            """;
        yield return $$"""
            CREATE FUNCTION "{{owner}}"."StringLength" (textVal VARCHAR(255))
            RETURN VARCHAR(12)
            BEGIN
            return Integer.toString(textVal.length());
            END
            """;
        yield return $$"""
            CREATE FUNCTION "{{owner}}"."IdentityString" (textVal VARCHAR(255))
            RETURN VARCHAR(255)
            BEGIN
            return java.util.Objects.requireNonNull(textVal);
            END
            """;
        yield return $$"""
            CREATE FUNCTION "{{owner}}"."IsDate" (textVal VARCHAR(255))
            RETURN INTEGER
            BEGIN
            try {
                java.time.LocalDate.parse(textVal);
                return 1;
            } catch (java.time.format.DateTimeParseException invalid) {
                return 0;
            }
            END
            """;
        yield return $$"""
            CREATE FUNCTION "{{owner}}"."AddValues" (x INTEGER, y INTEGER)
            RETURN INTEGER
            BEGIN
            return Math.addExact(x, y);
            END
            """;

        // OpenEdge disallows TOP in a view. Rank the live totals by counting
        // products ahead of each one, with the product ID breaking ties.
        // The fixture resets views in reverse creation order before dropping tables.
        yield return $$"""
            CREATE VIEW "{{owner}}"."ProductSales" ("ProductId", "AmountSold") AS
            SELECT "ProductId", CAST(SUM("Quantity") AS INTEGER)
            FROM "{{owner}}"."LineItem"
            GROUP BY "ProductId"
            """;
        yield return $$"""
            CREATE VIEW "{{owner}}"."GetTopTwoSellingProducts" AS
            SELECT s."ProductId", s."AmountSold"
            FROM "{{owner}}"."ProductSales" s
            WHERE (
                SELECT COUNT(*)
                FROM "{{owner}}"."ProductSales" p
                WHERE p."AmountSold" > s."AmountSold"
                   OR (p."AmountSold" = s."AmountSold" AND p."ProductId" < s."ProductId")
            ) < 2
            """;
    }
}
