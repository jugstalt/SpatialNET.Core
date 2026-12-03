# Changelog

All notable changes to SpatialNET are documented in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/). All six packages (`SpatialNET.Core`, `SpatialNET.Extensions`, `SpatialNET.Imp`, `SpatialNET.IO`, `SpatialNET.Network`, `SpatialNET.Network.Building`) share one version.

## [Unreleased]

### Added

- `ConnectionDecision.ConnectAndReport` (ADR 0055): connect or split as with `Connect` and add a `ConnectionReported` or `SplitReported` diagnostic, for data errors the network should not wait for (the notes are the list of places to fix).
- `BuildDiagnostic.NodeTypeId` and `EdgeTypeId`: the pair of types the host's rule was asked with, for the refused and reported connections, so the host can name the rule that decided.

### Changed

- `UnionAll` of polygons cancels opposite segments of the oriented rings before the overlay (ADR 0056): borders shared by neighbours, e.g. of a coverage of parcels, need no noding. A grid of 40,000 shuffled squares united in blocks of 1,000: 23.8 s before, 0.9 s after. The results stay those of the overlay up to the grid.
- The nesting of the rings of a polygon tests a ring only against rings whose envelope contains its own (STR index, #38): unions with thousands of separate parts no longer slow down quadratically.
- `UnionAll` of polygons passes parts that meet no other part and lie on the grid of the call into the result unchanged, past the overlay (ADR 0057): uniting results of earlier unions with the same `gridSize` no longer nodes their separate parts again.
- `UnionAll` of polygons takes inputs whose rings meet only in vertices (holes touching their shell, parts touching), as overlay results have them, without normalising them by an overlay first; the hole assignment of the overlay and the nesting of rings use an STR index and a locator by bands for rings asked many times (ADR 0057). The union of two results of 2,200 rings each: 5.1 s before, 1.1 s after; the check whether rings may be taken as they are finds the pairs of segments with an STR index instead of a sweep over x. A dissolve of 3.1 million cadastral polygons by land use in a host: 36 minutes with ADR 0056 alone, 14 minutes with ADR 0057.

## [0.10.0-preview.8] - 2026-11-22

### Added

- Connecting and splitting by the host's rules (ADR 0055): `NetworkBuildOptions` gets `HelperNodeType` (the helper type at the end of a line; ends join only with ends of the same helper type), `Connect` (whether a line end connects to a real node), `Split` (whether a node splits the inside of a line) and `Partition` (real nodes of different partitions at one place are no conflict). `Connect` and `Split` answer with `ConnectionDecision` (`Connect`, `Ignore`, `Report`) and are asked once per pair of types; `Report` adds a `ConnectionRefused` or `SplitRefused` diagnostic. `BuildDiagnostic.Sources` names the sources involved. Without the callbacks the build is unchanged.
- `NetworkType.Helper` marks node types of helper nodes, for example one per tier: matched by `untyped` (`untyped & [Low, *, *]`), not by `*` or a pattern without `untyped`.

### Changed

- Breaking: `INetworkIdFactory.NewHelperNode(Coordinate location, int typeId)` gets the type of the helper node, since helper nodes of different types may share a location.

## [0.10.0-preview.7] - 2026-11-20

### Added

- Type patterns combine terms with `&` (and): `Mittelspannung.* & !Mittelspannung.Freileitung | Niederspannung.*`. `&` binds tighter than `|`, `!` negates a single term. A leading `!` in a pattern without `&` and without another `!` still negates the whole pattern as before (`!a | b` is every type except a and b). A pattern that matches no type is an error.

## [0.10.0-preview.6] - 2026-11-18

### Added

- Type patterns can be negated: a leading `!` means every type of the kind except the ones the pattern matches, for example `![*, BoxConnector, *]` or `!a | b` (every type except a and b; helper nodes stay out, as with `*`). A pattern that excludes every type is an error. Value names must not start with `!` any more.
- Coincident real nodes (ADR 0054): `NetworkBuilder.ResolveCoincidentNodes` lets the host decide about real nodes within the tolerance of each other, once per group and before the first write: the index of the node that stays, or -1 for the `RealNodesTooClose` conflict of ADR 0050 (still the default without a resolver). The other nodes are merged into the winner: not written, no splits, no `IsolatedNode` note, listed in the new `BuiltNode.Merged` (`CoincidentNode`: id, type, location, source) so the host can keep them as aliases, with one `NodesMerged` diagnostic per group.

## [0.10.0-preview.4] - 2026-11-16

### Changed

- `Clip` of a polygon cuts the rings directly at the rectangle (chains inside, linked along the border on the grid) instead of running the overlay, with exactly the result of the overlay (vertices, Z and M, orientation, start points and order of the rings). Where a vertex, crossing or corner comes within two grid units of another segment or of the border, or segments cross in the rectangle, the overlay still decides. A polygon of 8 vertices cut by the map extent: about 1.6–2 µs and 4.5 KB instead of 10–11 µs and 27 KB; 50 vertices 3–4x, 200 vertices 2–3x faster; 12,000 to 100,000 vertices 2.5–4x faster with half the memory. Benchmarks: `SmallClipBenchmarks` (8, 50, 200 vertices; border, half, visible), `--quick-clip` also measures the overlay and a window off the vertices.

## [0.10.0-preview.3] - 2026-11-16

### Added

- Networks (ADR 0049): a new package `SpatialNET.Network` for graphs of nodes and edges made from utility or street networks. The host stores the graph and hands out nodes and edges by id, many at once, through `IGraph<TNodeId, TEdgeId>`; the searches read only the part they visit. Types are vectors of facets in a `TypeRegistry`, resolved from patterns such as `[*, BoxConnector, *]`, `Low.*` or `untyped` into a `TypeSet`. Weights of four kinds (`Length`, `Absolute`, `PerLength`, `LengthOverValue`) with a fallback, the normal switching state on the records and deviations per search (`NetworkState`: blocked nodes are reached but not passed, disabled edges, directions). `Reach` (every reachable node in order of cost, lazily, from one or more start nodes) and `ShortestPath` (Dijkstra; equal costs decided by the order of the host), with type filters and a maximum cost. `InvalidGraphException` for data that cannot be a network. New concept page "Networks".
- `SpatialNET.Imp`: `InMemoryGraph` (a network in memory, also keeping the source of each edge) and `ShardedGraphBase` (a cache of whole shards for hosts that store their network in a database; the host implements `FindShards` and `LoadShard`). `SpatialNET.Imp` now references `SpatialNET.Network`.
- Building networks (ADR 0050): a new package `SpatialNET.Network.Building` with `NetworkBuilder`. It joins the host's line ends and points within a tolerance into nodes (a hash grid and union-find, independent of the input order; points of the host become real nodes, the rest helper nodes at the mean of their ends), splits lines at real nodes and T junctions (and at crossings with `NodeAtCrossings`, for street networks), gives every edge its range on the source line, a share of a surveyed length and the weights of the line (values of kind `Absolute` split by length), takes ids from the host's `INetworkIdFactory`, assigns shards from polygons (`ShardRegion`, optionally by type), checks everything that can fail before the first write (`NetworkBuildException` with all conflicts) and writes all nodes, then all edges, to an `INetworkWriter`. Optional `IProgress<BuildProgress>` per phase and a `CancellationToken`; notes such as nodes outside every region in the `BuildResult`. `NetworkPathGeometry.ToPolyline` draws a way from the source lines. No vertex moves. About 13 s for 3 million lines.
- `SpatialNET.Network`: `INetworkWriter`, `BuiltNode` and `BuiltEdge`; `InMemoryGraph` implements the writer, so a network can be built straight into memory.
- Benchmarks: `NetworkBenchmarks`, `NetworkBuildBenchmarks`, `--quick-network` and `--quick-build` on a synthetic network of radial local networks with up to 3 million nodes.
- Playground: a network view of its own (`network.html`, ADR 0050): draw or load points and lines with a type each, build with tolerance and the split options, show real nodes, helper nodes and edges, the diagnostics and conflicts, and the shortest path between two clicked nodes (`/api/network/build`, `/api/network/path`).
- Tracing (ADR 0051): `SpatialNET.Network` gets `Trace` (one run per source, stopping at blocked nodes and at the other sources, reporting a node once per source with the cost from it), `TraceEdges` (every edge a run passes or enters, for drawing a supply area), `Supply` (the sources of every sink: empty for not supplied, more than one for multiple supply; a breadth-first search without costs, with an optional `IProgress<SupplyProgress>`) and `FindUnsupplied`. The memory of a run is bounded by its supply area. Playground: sources can be marked in the network view, supply areas are coloured, and sinks that are not or multiply supplied are marked.
- Network rules (ADR 0052): `SpatialNET.Network` gets `NetworkRule` (built with `ForNodes`/`ForEdges`, `AtEndsWhereNode`/`AtEndsWhereNodeIsNot`, `CountEdges`/`CountOtherEdges`, `Between`/`AtLeast`/`Exactly`/`None` and `AsWarning`), a rule as a row of plain values (`NetworkRuleDefinition`, `FromDefinition`, `ToDefinition`; patterns as text, several separated by `|`) and `NetworkValidation` with `ValidateNodes`, `ValidateEdges` and `Validate` on `IGraph`. A rule counts the direct neighbours of a node, or the other edges at each chosen end of an edge, and compares the count with a range; the switching state does not matter. The checks stream: they read their input in blocks of about a thousand, ask the graph in batches and yield `RuleViolation`s in input order, so a check over every edge of a network with 1 million edges takes about 2 s through a shard cache when the edges are sorted by shard. Playground: a table of rule rows in the network view marks the violations on the map (`/api/network/validate`).

- Fast label points for map labelling (`Shapes`): `FastPolygonLabel` gives one interior point as cheaply as possible (the area centroid if it is inside, by even-odd over all rings without typing them, otherwise the middle of the widest stretch of the horizontal line through it, then `PointOnSurface`, then `Polylabel`); two passes over the vertices and no allocation. `FastAlternativePolygonLabelsLazy` yields further interior points lazily after the first one failed a collision test, on horizontal scanlines (first through the seed, then halving the envelope), closest to the seed first, with `AlternativeLabelOptions` (`Separation`, `MinClearance`, `MaxCount`, `MaxScanlines`, `CancellationToken`); a few hundred bytes per sequence. 100,000 vertices: about 0.4 ms for the first point, 0.13 ms for the first alternative (ADR 0053).
- Benchmarks: `ClipBenchmarks` and `LabelBenchmarks` (smooth, concave polygons of 1,000, 12,000 and 100,000 vertices, one ring and with holes), `--quick-clip` and `--quick-label`.

### Changed

- `NetworkBuilder` allocates about 40 % less and builds about 45 % faster (3 million lines: 13 s and 5.4 GB instead of 24 s and 8.8 GB): no enumerator per neighbour query, the groups of joined points by a counting sort instead of a list per group, the splits in one sorted array instead of a list per part, no LINQ in the per-group and per-part work, capacity hints. Same nodes, edges, ids, output order and notes.

### Fixed

- `Clip` (and `Intersection`/`Difference` with an envelope prefilter) of a large, noisy polygon cut by the rectangle took nearly quadratic time and memory, up to an `OutOfMemoryException` (a ring of 100,000 vertices: 2.1 s and 930 MB). The prefilter projected every vertex of a ring part outside the rectangle onto its border, so a noisy outer run became tens of thousands of overlapping segments on one border line, and the noder routed each of them through every hot pixel on that line. An outer run is now replaced by its net path along the border (start, corners passed, end; the winding of every interior point is unchanged). The noder also looks up the hot pixels of a segment in an x or a y order, whichever range is shorter. Now 0.1 s and 65 MB.

## [0.10.0-preview.2] - 2026-11-08

### Fixed

- A stack overflow (process crash) when clipping or overlaying polygons with very large rings, for example `MvtTileBuilder` on a polygon of a few hundred thousand vertices: the union-find of the planar graph (and of `Validate`) was recursive, and its chains grow with the number of vertices. It is now iterative (path halving, the graph also unites by size). The Douglas-Peucker step of the topology-preserving `Simplify` (`preserveTopology: true`, `MvtTileOptions.PreserveTopology`) no longer recurses either. Regression tests run clip, union, validation, simplification and a vector tile on rings of 200,000 vertices on a thread with a 256 KB stack.

## [0.10.0-preview.1] - 2026-11-08

### Added

- Mapbox Vector Tiles (MVT 2.1) in `SpatialNET.IO`, without new dependencies (ADR 0048): `Mvt.Encode`/`Mvt.Decode` (hand-written protobuf, deduplicated keys and values, optional feature id, gzip helpers), `MvtGeometry` (MoveTo/LineTo/ClosePath commands), `TileGrid` for any CRS (origin upper left or lower left, resolutions or scales + dpi, the standard WebMercator grid and the detection of standard zooms) and `MvtTileBuilder`, which clips world geometries to the tile plus buffer, simplifies, rounds to the extent, drops collapsed parts and enforces the MVT winding. New concept page "Vector tiles (MVT)".

## [0.9.0-preview.1] - 2026-10-29

### Changed

- Faster on the cases of a host benchmark (gView GIS, UTM metres, BenchmarkDotNet short runs, `HostPredicateBenchmarks` and `HostOverlayBenchmarks`, `--quick-host`); every result except that of `UnionAll` of polygons is bit for bit the same as before.
  - `PreparedGeometry.Contains` of an area has a fast path: the position of the vertices and the contacts of the segments with the boundary through the segment index, and two exact witnesses for "not contained" (a vertex outside, a segment that crosses a single boundary segment). Only a contact with the boundary without a witness still runs the DE-9IM matrix. A filter polygon of 2,000 vertices against 3,000 features takes 19 ms instead of 12.1 s (9.2 GB fewer allocations), one of 50 vertices 5 ms instead of 145 ms.
  - The overlay core no longer builds a text key of every ring to cancel coincident rings (a hash of the points decides first), rounds crossings in floating point where a strict error bound allows it, sweeps in arrays and assigns holes with an envelope prefilter. `Clip` of a polygon of 5,000 vertices 32 ms instead of 60 ms, of 2,000 small polygons 2.6 ms instead of 17 ms.
  - `UnionAll` of polygons runs in one overlay of all inputs instead of the cascade (ADR 0047): every input becomes rings oriented by their nesting (inputs whose rings meet are normalised first), and one overlay with `FillRule.Positive` unites them. 100 overlapping blobs take 7 ms instead of 45 ms, 1,000 blobs 118 ms instead of 871 ms (58 MB instead of 762 MB). The area and the parts are the same; vertices can differ by about one grid cell where edges cross, and the parts follow the input order. Polylines and multipoints keep the cascade.
  - `Buffer` of a single point (in general: a single convex raw ring with vertices well apart on the grid) skips the overlay, whose result is then known exactly: 100 points take 0.64 ms instead of 4.3 ms.

## [0.8.0-preview.1] - 2026-10-27

### Added

- `SnapTo` (ADR 0046): moves the vertices of a geometry that lie within a tolerance of a target onto it, as the step before an exact operation when data misses by a little: `cutter.SnapTo(polygon, 0.01).Cut(polygon)`. A corner of the target wins over an edge. `SnapMode.Ends` (the default for lines) moves only the loose ends of open paths: an end short of the target moves to the nearest point or, with `SnapEnds.Extend`, along its last segment, and an end that runs over the target by less than the tolerance is cut back. `SnapMode.Vertices` (the default for polygons) snaps every vertex and inserts the corners of the target into the segments, so that neighbouring areas share their boundary. Points and multipoints snap as points. The tolerance is required, Z and M of a moved point stay, and the result is not made valid. Compared with the NTS `GeometrySnapper`, which moves vertices only onto vertices.
- Playground: the entry `snapTo`, and a snap tolerance ("Snap B to A") with a mode for `cut`, `relate`, all predicates and the overlays. The result says how far B moved, a cut that did not cut names a loose end of the cutting line close to the edge, and the alternatives of the predicates name `SnapTo` first. Found with a cutting line snapped onto an edge on the map: the map snaps in Web Mercator, the playground computes in UTM, where the end lies millimetres beside the edge, so the cut worked only sometimes.

## [0.7.0-preview.1] - 2026-10-27

### Added

- `Triangulation.Viewshed` (ADR 0044): the part of a surface that can be seen from a point, as a polygon, from the height of the eye, the height of the target, a distance and a number of rays. Along every ray the visible stretches are exact; the stretches are joined to slices of the angle without an overlay, so 360 rays on 10,000 points take about 75 ms. Playground entry `viewshed` and a cookbook recipe. `Drape` and `LineOfSight` share the height profile of a line with it.
- `Smooth` and `SmoothToTolerance` (ADR 0043): rounds the corners of a polyline or the rings of a polygon, for any kind of line (contour lines, rivers, roads). Two methods: `SmoothingMethod.Chaikin` (corner cutting; the curve stays inside the hull of the vertices) and `SmoothingMethod.CatmullRom` (a centripetal spline through every vertex). The ends of an open path stay, a closed path is smoothed all the way round, and Z and M are interpolated linearly, so a contour line keeps its height. `Triangulation.Resample(cellSize)` smooths the surface: the heights of a grid by natural neighbour take the place of the inner measurements, border and break lines stay; contour lines and bands of it have no creases at the old triangle edges. Playground entry `smooth`, parameters `cellSize` and `smooth` for `contour` and `contourBands`, a cookbook recipe, and a `--quick-terrain` measurement.
- `Triangulation.ContourBands` (ADR 0042): the areas of a surface between heights, the filled version of the contour lines. One polygon per band (below the first height, between two, above the last), the bands tile the surface and share their boundaries along the contour lines exactly. Playground entry `contourBands`.

### Changed

- `Triangulation.Refine` is about twelve times faster (ADR 0045): the points are inserted one at a time into a mesh that is changed in place (flips, split edges, the worst triangle first) instead of rebuilding the triangulation after every round. 100,000 points take 2.2 seconds instead of 28, and the mesh has about a quarter fewer triangles.

## [0.6.0-preview.1] - 2026-10-27

### Added

- Natural neighbour interpolation, quality meshes and questions about whole surfaces (ADR 0041), on a `Triangulation`: `InterpolateNaturalNeighbour` (the smooth height after Sibson: continuous, exact for a plane, within the range of the heights; the linear height where there are break lines), `Refine` and `MinAngle` (Delaunay refinement after Ruppert: points are added until no angle is below a limit and no triangle above a size, the border and the break lines stay, the new points lie on the surface), `Volume(other)` (the volume between two surfaces, exact over the common area: cut and fill), `SlopeZones` (one polygon per slope class) and `LineOfSight` (whether the ground blocks the view from one point to another). `Drape` and `LineOfSight` look up long lines in pieces along the line, so that a diagonal across a large surface is several times faster. A `--quick-terrain` measurement in the benchmarks. Playground entries `naturalNeighbour`, `refine`, `slopeZones`, `lineOfSight` and `surfaceVolume`, a section in the concept page and glossary entries.
- Terrain analysis on a `Triangulation` (ADR 0039): `Gradient`, `Slope` (degrees), `Aspect` (the direction of descent, clockwise from north), `SurfaceArea` (per triangle and total) and `Volume(z)` (exact: the volume above and below a horizontal plane), and `Drape(line)`, which lays a polyline over the surface with the height as Z and the distance along the line as M, with a vertex on every edge it crosses; parts outside the surface are left out. Playground entries `Drape`, `SteepTriangles` and `TerrainVolume`, a cookbook recipe for the height profile of a road.
- Point events (ADR 0040): `PointEvent<T>` and `PointEvents.Between`, `Within` (the line events that contain each point, one result per pair) and `Outside` (the check for gaps); `LocateEvents` draws a whole table of line events or point events on the route, one entry per event with its geometry, with the index of the route built once. Playground: a new parameter type `text` for tables of events (`from..to value` or `m value` per line) and the entries `LocateEvents` and `IntersectEvents`.
- Documentation: a section "Delaunay or constrained?" on the concept page, with a tested example in which a ditch is lost without its break line.
- `VoronoiDiagram`, `VoronoiEdges`, `DelaunayEdges` and `VoronoiCell` (ADR 0036): the Voronoi diagram of the vertices of a geometry, cut to a clip area (a polygon, by default the widened envelope), one cell per distinct site with the site (and its Z) beside it, in the order of the sites. The cells have no gaps and do not overlap, their corners are rounded to a grid, and they are valid; two cells share the corners of a common edge exactly. Faster than the NTS `VoronoiDiagramBuilder` by a factor of 2 to 4 (measurements in the ADR). `VoronoiEdges` gives the lines between the cells, `DelaunayEdges` the edges of the Delaunay triangulation, each once.
- `Triangulation` (ADR 0037): the triangulation as an immutable, thread-safe surface. Vertices, triangles with their neighbours, `Locate` (the triangle that contains a point, exact, with an index), `InterpolateZ` (the height at a point, exact on a plane), `Contour` (the line of one height, closed where it returns) and `ToPolygons`, `Edges`, `ConstrainedEdges`. `Triangulation.FromPoints` is the Delaunay triangulation.
- `Triangulation.FromPointsAndLines` and `Triangulation.FromPolygon`, and `Shapes.Triangulate(IPolygon2D)` (ADR 0038): the constrained Delaunay triangulation, for **break lines** that must be edges (ridges, ditches, boundaries), and the triangles inside a polygon (even-odd, holes left out; `n − 2` triangles, two more per hole). Constraints are inserted by flips with exact predicates; constraints that cross are noded like in an overlay, and only then rounded to the grid. Compared with the NTS `PolygonTriangulator` by triangle count and area; for a smooth boundary of many thousand vertices it is faster than NTS (measurements in the ADR).
- `Triangulation.FromPolygon` is much faster for polygons with very many vertices (ADR 0038): a valid polygon is triangulated by ear clipping (holes joined by bridges) and exact flips with the rings fixed, which ends in the same constrained Delaunay triangulation without building the Delaunay triangulation of all vertices. A smooth ring of 100,000 vertices takes 0.4 s instead of 9.8 s (NTS `PolygonTriangulator`: 1.2 s). Invalid polygons and every input the fast path cannot take use the previous path.
- Playground: entries for `VoronoiDiagram`, `VoronoiEdges`, `DelaunayEdges`, `Triangulate`, `ConstrainedDelaunay`, `InterpolateZ` and `Contour` with examples (terrain with contour lines at an interval, a U shape with a break line, service areas within a boundary). The second input of an algorithm can now be **optional** (the clip area of the Voronoi diagram). Parts of a result that are empty are no longer sent to the map.
- Documentation: a concept page "Triangulation, Voronoi and terrain", two cookbook recipes (service areas, height at a point and contour lines), glossary entries, and a `--quick-voronoi` measurement in the benchmarks.
- `Interpolate(distance, offset) and `InterpolateByM(m, offset)` (ADR 0035): the point on the line moved sideways, positive to the left of the direction of the line, negative to the right. `ProjectDetailed` with the value type `LineProjection`: position, nearest point, distance and the **signed offset** of a point, also within a window of lengths, so that `Interpolate(Position, Offset)` gives a point beside the line back. At a vertex the direction is that of the segment that ends there, where NTS takes the one that starts there (documented, tested).
- `LocateFeature` (ADR 0034): the reverse of `LocateBetween`, from a polyline or polygon to the ranges of M along a route where it lies. The feature is widened by a required tolerance and cut with the route; every piece gives a range from its lowest to its highest M, touching ranges are joined. A parcel next to a road becomes "from 4 200 to 4 900", ready to be stored as an event.
- `LineEvent<T>` and `LineEvents` (ADR 0033): interval arithmetic on the event tables of a route, the events being ranges of M values with attributes of the host's choice. `Intersect` (where do two tables hold at the same time), `Union` (the route cut at every boundary, with a function for each of the cases both, only the first, only the second), `Difference` (what one table has that the other lacks), `Dissolve` (join neighbours with equal values), `Clip` and `At`. It computes with the numbers only: no geometry, no factory, no database access; the host hands over the rows and groups by route itself. New concept page "event tables", a cookbook recipe from the tables to the lengths of the pieces on the road, and glossary entries (also for linear referencing, M and calibrating in the German glossary).
- `LocateBetween` and `LocateAlong` (ADR 0032): every stretch of a line whose M lies in an interval (one path per run of consecutive segments, in the direction of the line), and every point where M has a value (as a multipoint). Unlike the first-hit `...ByM` methods, they find all of it when M is not monotonic. Playground entries for both.
- `Project(point, from, to)` and `ProjectToM(point, from, to)` (ADR 0031): the nearest point within a window of lengths, so that a line that crosses itself or doubles back (hairpin, loop) can be told apart by pass. The result is still a length (or M) on the whole line; "after a position" is the window `[position, Length()]`.
- `CalibrateM` and `MExtrapolation` (ADR 0030): gives a polyline M values from anchor points that carry M. Each anchor is projected onto the line, a vertex is inserted at its position, and M is interpolated linearly in the length along the line between the anchors, so `ProjectToM` and `InterpolateByM` answer from the calibrated line. `maxSnapDistance` is required and an anchor beyond it is an error; before the first and after the last anchor M stays empty (`None`), is clamped or continues linearly. The concept page "linear referencing" has a section on it.

### Fixed

- Voronoi cells at the hull for almost collinear sites (ADR 0036): the circumcentre of an almost flat triangle is computed exactly (it was infinite or pointed the wrong way), and where a cell edge crosses the clip rectangle the point comes from the bisector of the two sites, not from the far ends of the edge. Found by stress tests (`tests/SpatialNET.Tests/Stress`); the same stress tests also found a negative `Volume` from rounding, an `Aspect` of exactly 360 and a wrong height in `Drape` for a line that runs almost along an edge of the triangulation, all fixed.

## [0.5.0-preview.1] - 2026-10-22

### Changed

- The playground is in English (labels, messages and the names of the examples). The German documentation pages now have the same file and folder names as the English ones (`docs/de/concepts/`, `getting-started.md`, `host-integration.md`, `glossary.md`, `cookbook.md`), so the language switch lands on the same page.
- **Breaking (before 1.0):** the concrete classes of `SpatialNET.Imp` (`Point`, `Point3D`, `PointM`, `Point3DM`, `PointSequence`, `MultiPoint`, `Path`, `Ring`, `Polyline`, `Polygon`) are now `internal`; use `ImpGeometryFactory` to create geometries. They clashed with the types of hosts that import the namespace (ADR 0028).
- **Breaking (before 1.0):** `Hull.ConvexHull` moved to `Shapes.ConvexHull`, and the class `Hull` is gone. The extension call `geometry.ConvexHull()` is unchanged; only a static call `Hull.ConvexHull(geometry)` must be adapted (ADR 0028).
- `PreparedGeometry` is now thread-safe after construction (ADR 0024): its segment index is the immutable `SpatialIndex<int>`. Preparing and querying small polygons is somewhat slower (about a millisecond or less per polygon), large polygons are on a par or faster.

### Fixed

- The point-in-ring test (used by `Locate`, `Distance`, `NearestPoints`, `IsWithinDistance` and the nesting of rings) decided a point within about 1e-80 of an edge by a floating-point crossing; the side is now decided exactly (orient2d), like in the prepared geometry (found by a stress test).
- Snap rounding: a crossing that lies within rounding error of a pixel border could be routed through its hot pixel by only one of the two segments, so that output edges crossed (found by a stress test, very rare). Both segments now pass through the pixel of their crossing.
- A vertex no longer loses its Z in overlays, `Cut`, `Simplify` and `OffsetCurve` when the other end of its only segment has none; the end points of a segment keep their own Z, as they already did for M.
- `ConvexHull` now respects `SupportsZ` of the factory.
- The documentation of `Union` and `UnionAll` for polylines no longer claims "maximal paths": a path is cut where different input lines meet or end (behaviour unchanged).
- ADR 0017 and the concept page state that a length exactly on the boundary of two paths belongs to the end of the earlier path (behaviour unchanged).

### Added

- Documentation: one page per predicate (`docs/en/concepts/predicates/`, `docs/de/concepts/predicates/`) with its DE-9IM pattern, a table of 27 situations computed with the library itself, the details that surprise (points and lines, closed lines, `Contains` versus `Covers`), and the alternative with a tolerance. The overview page has the matrix of all predicates against all situations.
- Playground: every predicate shows the distance of its inputs and, below it, the call that asks with a tolerance (`IsWithinDistance`, `Buffer`, …), and a note says when a `false` is only a rounding difference (a point drawn "on" a line is rarely exactly on it). The predicates stay exact; the library has no global tolerance.
- `DelaunayTriangles`, `ConcaveHull` and `ConcaveHullByRatio` (ADR 0029): the Delaunay triangulation of the vertices of a geometry (a flat list of triangles, with exact predicates), and a concave hull that takes triangles away from its border. Playground entries for all three.
- Playground: WKT with Z and M. Every input has a WKT field, every result shows its WKT with a copy button, `POST /api/convert` converts between WKT and GeoJSON, the projection keeps Z and M, and `InterpolateByM`, `ProjectToM` and `SubstringByM` are available with the examples that carry M.
- The public API is tracked with `Microsoft.CodeAnalysis.PublicApiAnalyzers` (`PublicAPI.Shipped.txt` holds the API of `v0.4.0-preview.1`, `PublicAPI.Unshipped.txt` the changes since), and `tools/ship-public-api.ps1` moves the entries at release time. ADR 0028 records the criteria for version 1.0.
- Documentation: a Cookbook (`docs/en/cookbook.md`, `docs/de/cookbook.md`) with ten tested recipes, and new sections in Host integration on threads and mutable geometries, units and the grid, errors and edge cases, choosing the right tool, reading and writing, and a checklist.
- `RemoveHoles`, `RemoveSmallParts`, `SnapToGrid` and `ReducePrecision` (ADR 0027): remove holes and parts below a size, round to a grid (may leave a polygon invalid), and reduce precision with a valid result. Playground entries for all four.
- `MinimumRotatedRectangle`, `MinimumBoundingCircle` (with the value type `Circle`) and `Polylabel` (ADR 0026): the tightest rectangle and the smallest circle around a geometry, and the best place for a label in a polygon. Playground entries for all three.
- `Translate`, `Scale`, `Rotate` and `Transform` (ADR 0025): coordinate transformations for every geometry kind, keeping Z and M and the orientation of polygon rings. `IsSimple`, `IsClosed`, `IsRing` and `EqualsExact`: checks about the form of a geometry. `HausdorffDistance`: the discrete Hausdorff distance. Playground entries for all of them except `Transform`.
- `PreparedGeometry.Distance`, `IsWithinDistance` and `NearestPoints` (ADR 0024), with the same results as the unprepared methods.
- `LineMerge` (ADR 0023): joins the paths of a polyline where exactly two path ends meet (exact, optionally directed). `Polygonize` (ADR 0023): the areas a polyline encloses, one polygon per bounded face, noded on the grid. Playground entries for both.
- `Locate` and the public `Location` enum (ADR 0022): where a point lies relative to a geometry (inside, boundary, outside), exact like the predicates; also `PreparedGeometry.Locate`.
- `Clip` (ADR 0022): a geometry cut to a closed rectangle, with fast paths (completely inside: a copy without rounding, no contact: empty). Playground entry.
- Helpers on `Envelope2D` (`Intersects`, `Contains`, `Union`, `Intersection`, `Expand`, `Center`) and `Envelope2D.ToPolygon`.
- `SpatialIndex<T>.Join` and `SelfJoin` (ADR 0021): all pairs of two indexes, or of different entries within one, whose envelopes meet (optionally widened by a distance), found by walking the trees together. `SelfJoin` returns every unordered pair once.
- `MakeValid` (ADR 0020): repairs a polygon by even-odd normalisation through the overlay core (not the OGC `ST_MakeValid`), and cleans polylines and points of non-finite and duplicate points. Playground entry.

## [0.4.0-preview.1] - 2026-10-21

### Added

- Measure and point helpers (ADR 0019): `NearestPoints`, `IsWithinDistance` and `PointOnSurface` in `Measures`, and `Boundary`, `Densify` and `Reverse` in the new `Constructions`. Playground entries for all six.
- `UnionAll`: the union of many polygons, polylines or multipoints (dissolve), as a cascaded union over the STR packing of the spatial index with one grid for all steps (ADR 0018); far faster than folding `Union` for many inputs.
- Linear referencing on polylines (ADR 0017): `Interpolate`, `Project` and `Substring` by length, and `InterpolateByM`, `ProjectToM` and `SubstringByM` by M value (first hit along the line). Playground entries for the length variants.
- WKB reading and writing in `SpatialNET.IO` (ADR 0016): `Wkb.Read`/`Read<T>`/`ReadAll` accept ISO WKB and EWKB in either byte order, `ToWkb` writes ISO WKB (little endian) with Z and M. An SRID is read and discarded; curves are not supported.

## [0.3.0-preview.1] - 2026-10-21

### Added

- M values (ADR 0015): `Coordinate.M`/`HasM`, the geometry interface `IPointM` and `IGeometryFactory.SupportsM` (default `false`). Overlays, `Cut`, `Simplify` and `OffsetCurve` carry M and interpolate it at new vertices like Z; `Buffer` and `ConvexHull` produce none. M never influences a computation.
- WKT reads and writes `M` and `ZM` (`WktOptions.MMode`); GeoJSON stays without M.
- Reference implementation: `PointM`, `Point3DM` and `ImpGeometryFactory(supportsZ, supportsM)`.

### Changed

- Breaking (pre-release): `Coordinate` has a fourth parameter `M`; its constructor and `Deconstruct` change.

## [0.2.0-preview.1] - 2026-10-21

### Added

- `SpatialIndex<T>`: a static, thread-safe spatial index over envelopes with a payload (STR-packed), with range queries (`Query`) and k-nearest-neighbours (`Nearest`), plus `ToSpatialIndex()` and `Query(IGeometry2D)` for geometries (ADR 0014).
- API compatibility check against the last published version at pack time (package validation).
- Contribution guide, issue and pull request templates.

## [0.1.0-preview.1] - 2026-10-21

First pre-release.

### Added

- Geometry interfaces, value types (`Coordinate`, `Envelope2D`) and the geometry factory contract (`SpatialNET.Core`).
- Algorithms as extension methods (`SpatialNET.Extensions`): overlays (`Intersection`, `Union`, `Difference`, `SymDifference`) with winding numbers, selectable fill rules and snap rounding to a grid; `Buffer` and `OffsetCurve`; `Cut`; `Simplify` (optionally topology-preserving); `ConvexHull`; spatial predicates with full DE-9IM and `Relate`; `Prepare()`; `IsValid`/`Validate`; measures (`Area`, `Length`, `Envelope`, `Centroid`, `Distance`).
- Reference implementation of the geometry interfaces and the factory (`SpatialNET.Imp`).
- WKT and GeoJSON reading and writing through the geometry factory (`SpatialNET.IO`).
- Playground: an interactive web application (ASP.NET Core + Leaflet) to try the algorithms on a map.
- Bilingual documentation (English leading, German): README, getting started, host integration, concepts, glossary, architecture decision records; API reference generated with DocFX.
- Continuous integration, documentation publishing and a tag-triggered release pipeline (GitHub Actions).

[Unreleased]: https://github.com/jugstalt/SpatialNET.Core/compare/v0.10.0-preview.3...HEAD
[0.10.0-preview.3]: https://github.com/jugstalt/SpatialNET.Core/compare/v0.10.0-preview.2...v0.10.0-preview.3
[0.10.0-preview.2]: https://github.com/jugstalt/SpatialNET.Core/compare/v0.10.0-preview.1...v0.10.0-preview.2
[0.10.0-preview.1]: https://github.com/jugstalt/SpatialNET.Core/compare/v0.9.0-preview.1...v0.10.0-preview.1
[0.9.0-preview.1]: https://github.com/jugstalt/SpatialNET.Core/compare/v0.8.0-preview.1...v0.9.0-preview.1
[0.8.0-preview.1]: https://github.com/jugstalt/SpatialNET.Core/compare/v0.7.0-preview.1...v0.8.0-preview.1
[0.7.0-preview.1]: https://github.com/jugstalt/SpatialNET.Core/compare/v0.6.0-preview.1...v0.7.0-preview.1
[0.6.0-preview.1]: https://github.com/jugstalt/SpatialNET.Core/compare/v0.5.0-preview.1...v0.6.0-preview.1
[0.5.0-preview.1]: https://github.com/jugstalt/SpatialNET.Core/compare/v0.4.0-preview.1...v0.5.0-preview.1
[0.4.0-preview.1]: https://github.com/jugstalt/SpatialNET.Core/compare/v0.3.0-preview.1...v0.4.0-preview.1
[0.3.0-preview.1]: https://github.com/jugstalt/SpatialNET.Core/compare/v0.2.0-preview.1...v0.3.0-preview.1
[0.2.0-preview.1]: https://github.com/jugstalt/SpatialNET.Core/compare/v0.1.0-preview.1...v0.2.0-preview.1
[0.1.0-preview.1]: https://github.com/jugstalt/SpatialNET.Core/releases/tag/v0.1.0-preview.1
