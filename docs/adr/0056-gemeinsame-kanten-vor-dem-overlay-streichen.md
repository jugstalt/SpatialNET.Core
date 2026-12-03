# Cancelling shared borders before the overlay of UnionAll

ADR 0047 unites polygons in one overlay of all their oriented rings. A host dissolved the land use of a cadastre with it (gView GIS, 3.1 million polygons of about 18 vertices): the polygons form a coverage, about 98 % of their segments are the border of a neighbour, run the other way. The overlay noded every one of them and threw almost all of them away again. With many separate parts, e.g. the buildings of a district, `PolygonStructure.Build` took most of the time instead: it tested every ring against every other (#38).

*German version: [0056-gemeinsame-kanten-vor-dem-overlay-streichen.de.md](0056-gemeinsame-kanten-vor-dem-overlay-streichen.de.md)*

## Consequences

- **Opposite segments cancel before the noding.** The union reads the sum of the windings of oriented rings (ADR 0047). A segment A→B of one ring and B→A of another add nothing to that sum anywhere, so `UnionAll` of polygons takes them out first: the segments of all oriented rings are rounded to the grid of the overlay, counted per undirected segment with their direction, and only what does not cancel goes on. The rest is chained into closed paths again (every point has as many segments going out as coming in) and handed to the overlay like the raw rings of the buffer (ADR 0006), with `FillRule.Positive` as before. A point keeps the first original coordinate that rounds to it, with its Z and M.
- **Always on, no switch.** Nothing cancels for polygons that don't share borders, and then the input goes to the overlay unchanged. A coverage that is not exact (T junctions, gaps, overlaps, vertices a little apart) still gives the union: only what matches cancels, the rest is noded as before.
- **Results:** the same area and parts as before, up to the grid. The vertices can differ by about one grid cell where a cancelled vertex had been a hot pixel for a segment passing within one cell of it, which is the tolerance ADR 0018 and 0047 already allow. Collinear vertices on a remaining border stay vertices of the result, as before.
- **Nesting with an index.** `PolygonStructure.Nesting` tests a ring only against the rings whose envelope contains its own, found with an STR index (`SpatialIndex`, ADR 0014) from 17 rings on; below that the plain loop. The result is the same, since a ring inside another lies inside its envelope; ties of the area resolve in the same order.
- **Speed:** a grid of 40,000 squares of 32 vertices, shuffled, united by the host in blocks of 1,000 with one grid: 23.8 s before, 0.9 s after (Morton order of the host included). 5,000 separate squares and their union with one more square: well under a second.
- **Tests (ADR 0008):** `UnionAllCoverageTests`: a grid of squares in both orientations is one polygon without holes; squares around a gap keep it as a hole and a square in it closes it; a polygon with a hole and the polygon in the hole become solid; a T junction, a gap of a millimetre and a duplicate give the union of the overlay; a coverage of rectangles with pieces left out equals the fold of `Union`; 5,000 separate parts. The tests of ADR 0018 and 0047 run unchanged.

## Considered Options

- A separate `CoverageUnion` as in JTS, which links the remaining edges into rings without an overlay (rejected: it needs an exact coverage and fails or gives slivers otherwise; the cancellation keeps the overlay for what is left and is correct for any input)
- A switch for the caller (rejected: it costs a hash per segment and changes nothing when no segment cancels)
- Cancelling the original coordinates instead of the grid points (rejected: neighbours whose shared vertices differ in the last bit would not cancel, though the overlay rounds them to the same point)
