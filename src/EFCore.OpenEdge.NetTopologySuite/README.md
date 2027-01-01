# NetTopologySuite storage for OpenEdge

Install this optional package alongside `EntityFrameworkCore.OpenEdge` to map NetTopologySuite geometry properties.

```csharp
using EntityFrameworkCore.OpenEdge.NetTopologySuite;

options.UseOpenEdge(connectionString).UseOpenEdgeNetTopologySuite();
```

If you supply EF's internal service provider, also call `services.AddEntityFrameworkOpenEdgeNetTopologySuite()` before building it.

OpenEdge BLOB columns store extended well-known binary (EWKB) with a nonnegative spatial reference ID and Z and M ordinates. Supported types include geometry, point, line string, polygon, their multi-geometry types and geometry collections. Standalone linear rings are unsupported because EWKB reads them back as line strings.

Use ordinary entity keys to select rows. Spatial functions, predicates and indexes are unsupported. Perform spatial operations on materialized values.

EF JSON serialization uses the standard NetTopologySuite WKT text representation. This representation omits the spatial reference ID and M ordinate. Use the binary column mapping when those values must round-trip.
