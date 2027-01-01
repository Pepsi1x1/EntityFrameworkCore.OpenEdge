# NetTopologySuite storage for OpenEdge

Install this optional package alongside `EntityFrameworkCore.OpenEdge` to map NetTopologySuite geometry properties.

```csharp
using EntityFrameworkCore.OpenEdge.NetTopologySuite;

options.UseOpenEdge(connectionString).UseOpenEdgeNetTopologySuite();
```

If you supply EF's internal service provider, also call `services.AddEntityFrameworkOpenEdgeNetTopologySuite()` before building it.

OpenEdge BLOB columns store extended well-known binary (EWKB) with a nonnegative spatial reference ID and Z and M ordinates. Supported types include geometry, point, line string, polygon, their multi-geometry types and geometry collections. Standalone linear rings are unsupported because EWKB reads them back as line strings.

For small geometries, configure a bounded binary column with `HasColumnType("varbinary(4096)")`. OpenEdge permits these columns in derived tables where it rejects BLOBs. The width applies to the complete EWKB payload. The provider checks the length before sending values to the driver.

EF can evaluate NetTopologySuite operations in a final projection after reading the geometries. A missing geometry produces null for a nullable or reference result, such as `(double?)row.Start!.Distance(row.End!)`. A non-nullable result retains ordinary CLR behavior.

The provider can translate null checks on lifted spatial values to SQL null checks on their inputs. It does not implement spatial SQL functions, spatial predicates or spatial indexes. Filter rows by ordinary columns before applying spatial operations to materialized values.

EF JSON serialization uses the standard NetTopologySuite WKT text representation. This representation omits the spatial reference ID and M ordinate. Use the binary column mapping when those values must round-trip.
