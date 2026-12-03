using SpatialNET.Internal;
using SpatialNET.Internal.Noding;
using SpatialNET.Internal.Overlay;

namespace SpatialNET;

public static partial class Overlays
{
    /// <summary>The number of geometries that are united together on one level of <c>UnionAll</c> (ADR 0018).</summary>
    private const int UnionGroupSize = 4;

    // ---------- UnionAll ----------

    /// <summary>
    /// Union of many polygons (ADR 0018, ADR 0047): all inputs in one overlay, on one grid. Each input is read under
    /// <paramref name="fillRule"/> as in <c>Union</c>.
    /// </summary>
    /// <param name="polygons">The polygons; empty ones are skipped.</param>
    /// <param name="fillRule">The fill rule for every input; default EvenOdd.</param>
    /// <param name="factory">The factory; <c>null</c> = <see cref="GeometryFactory.Default"/>.</param>
    /// <param name="gridSize">The grid size; <c>null</c> = cascade (global default, otherwise automatic from all inputs).</param>
    /// <returns>The union; an empty polygon for no input.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="polygons"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="gridSize"/> is not finite or not greater than 0.</exception>
    /// <exception cref="InvalidOperationException">No factory available.</exception>
    public static IPolygon2D UnionAll(this IEnumerable<IPolygon2D> polygons, FillRule fillRule = FillRule.EvenOdd, IGeometryFactory? factory = null, double? gridSize = null) =>
        (IPolygon2D)UnionAllCore(Materialize(polygons, nameof(polygons)), 2, fillRule, factory, gridSize);

    /// <summary>Union of many polylines, noded like <see cref="Union(IPolyline2D, IPolyline2D, IGeometryFactory?, double?)"/>: a path is cut where different input lines meet or end (ADR 0018).</summary>
    /// <param name="polylines">The polylines; empty ones are skipped.</param>
    /// <param name="factory">The factory; <c>null</c> = <see cref="GeometryFactory.Default"/>.</param>
    /// <param name="gridSize">The grid size; <c>null</c> = cascade (global default, otherwise automatic from all inputs).</param>
    /// <returns>The union; an empty polyline for no input.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="polylines"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="gridSize"/> is not finite or not greater than 0.</exception>
    /// <exception cref="InvalidOperationException">No factory available.</exception>
    public static IPolyline2D UnionAll(this IEnumerable<IPolyline2D> polylines, IGeometryFactory? factory = null, double? gridSize = null) =>
        (IPolyline2D)UnionAllCore(Materialize(polylines, nameof(polylines)), 1, FillRule.EvenOdd, factory, gridSize);

    /// <summary>Union of many multipoints (ADR 0018).</summary>
    /// <param name="multiPoints">The multipoints; empty ones are skipped.</param>
    /// <param name="factory">The factory; <c>null</c> = <see cref="GeometryFactory.Default"/>.</param>
    /// <param name="gridSize">The grid size; <c>null</c> = cascade (global default, otherwise automatic from all inputs).</param>
    /// <returns>The union; an empty multipoint for no input.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="multiPoints"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="gridSize"/> is not finite or not greater than 0.</exception>
    /// <exception cref="InvalidOperationException">No factory available.</exception>
    public static IMultiPoint2D UnionAll(this IEnumerable<IMultiPoint2D> multiPoints, IGeometryFactory? factory = null, double? gridSize = null) =>
        (IMultiPoint2D)UnionAllCore(Materialize(multiPoints, nameof(multiPoints)), 0, FillRule.EvenOdd, factory, gridSize);

    /// <summary>
    /// Union of many geometries of equal dimension (ADR 0018); points and multipoints count as one dimension,
    /// empty geometries are skipped.
    /// </summary>
    /// <param name="geometries">The geometries.</param>
    /// <param name="fillRule">The fill rule for polygonal inputs; default EvenOdd.</param>
    /// <param name="factory">The factory; <c>null</c> = <see cref="GeometryFactory.Default"/>.</param>
    /// <param name="gridSize">The grid size; <c>null</c> = cascade (global default, otherwise automatic from all inputs).</param>
    /// <returns>The union; an empty polygon if there is no non-empty input.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="geometries"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="gridSize"/> is not finite or not greater than 0.</exception>
    /// <exception cref="NotSupportedException">An element is of an unknown kind, or the non-empty inputs have different dimensions.</exception>
    /// <exception cref="InvalidOperationException">No factory available.</exception>
    public static IGeometry2D UnionAll(this IEnumerable<IGeometry2D> geometries, FillRule fillRule = FillRule.EvenOdd, IGeometryFactory? factory = null, double? gridSize = null)
    {
        var items = Materialize(geometries, nameof(geometries));
        foreach (var g in items)
        {
            GeometryAccess.EnsureKnown(g, nameof(geometries));
        }

        var dimensions = items.Where(g => !GeometryAccess.IsEmpty(g)).Select(OverlayRunner.Dimension).Distinct().ToList();
        if (dimensions.Count > 1)
        {
            throw new NotSupportedException(
                $"UnionAll of mixed dimensions ({string.Join("/", dimensions.Order())}) cannot be represented: results are dimension-homogeneous (ADR 0005/0018).");
        }

        return UnionAllCore(items, dimensions.Count == 0 ? 2 : dimensions[0], fillRule, factory, gridSize);
    }

    private static List<TGeometry> Materialize<TGeometry>(IEnumerable<TGeometry> source, string paramName) where TGeometry : class, IGeometry2D
    {
        ArgumentNullException.ThrowIfNull(source, paramName);
        var list = new List<TGeometry>();
        foreach (var item in source)
        {
            if (item is null)
            {
                throw new ArgumentNullException(paramName, $"The element at index {list.Count} is null.");
            }

            list.Add(item);
        }

        return list;
    }

    /// <summary>
    /// The union of many inputs (ADR 0018): the grid is resolved once over all inputs; polygons are then united in one pass
    /// (ADR 0047), lines and points in a cascade: ordered by STR packing of their envelopes and united in groups of
    /// <see cref="UnionGroupSize"/>, level by level.
    /// </summary>
    private static IGeometry2D UnionAllCore(IReadOnlyList<IGeometry2D> inputs, int dimension, FillRule fillRule, IGeometryFactory? factory, double? gridSize)
    {
        var f = GeometryFactory.Resolve(factory);
        var source = inputs.Count > 0 ? inputs[0] : null;
        var items = inputs.Where(g => !GeometryAccess.IsEmpty(g)).ToList();
        if (items.Count == 0)
        {
            return Empty(dimension, f, source);
        }

        // One grid for all steps, so that the grouping cannot change what the steps round to.
        double size = GridModel.Resolve(gridSize, [.. items]).Size;

        // A fill rule other than EvenOdd applies to the inputs once; the intermediate results are valid polygons.
        bool normalized = dimension == 2 && fillRule != FillRule.EvenOdd;
        var current = normalized ? items.Select(g => Normalize(g, 2, fillRule, f, size)).Where(g => !GeometryAccess.IsEmpty(g)).ToList() : items;

        if (current.Count == 1 && !normalized)
        {
            current[0] = Normalize(current[0], dimension, FillRule.EvenOdd, f, size);
        }

        if (dimension == 2 && current.Count > 1)
        {
            return UnionAreasInOnePass(current, normalized, f, size);
        }

        while (current.Count > 1)
        {
            var order = StrPacking.Order(current.Select(g => g.Envelope()).ToList(), UnionGroupSize);
            var next = new List<IGeometry2D>();
            for (int start = 0; start < order.Length; start += UnionGroupSize)
            {
                var group = order.Skip(start).Take(UnionGroupSize).Select(i => current[i]).ToList();
                var united = UnionGroup(group, 0, group.Count, dimension, f, size);
                if (!GeometryAccess.IsEmpty(united))
                {
                    next.Add(united);
                }
            }

            current = next;
        }

        return current.Count == 0 ? Empty(dimension, f, source) : current[0];
    }

    /// <summary>
    /// The union of many polygons in one overlay (ADR 0047): every input becomes rings oriented by their nesting (shells
    /// counter-clockwise, holes clockwise), whose winding number is 1 in its area and 0 outside; the sum over all inputs is positive
    /// exactly in the union (<see cref="FillRule.Positive"/>, as for the buffer). An input whose rings meet each other or themselves is
    /// normalised by the overlay first; inputs that are normalised already (<paramref name="valid"/>) are taken as they are.
    /// </summary>
    private static IGeometry2D UnionAreasInOnePass(List<IGeometry2D> items, bool valid, IGeometryFactory f, double size)
    {
        var grid = new GridModel(size);
        var all = new List<Part>();
        foreach (var item in items)
        {
            var polygon = (IPolygon2D)item;
            if (!valid && !HasSimpleRings(polygon))
            {
                polygon = (IPolygon2D)Normalize(polygon, 2, FillRule.EvenOdd, f, size);
            }

            all.AddRange(PolygonStructure.Build(polygon));
        }

        // a part that touches no other and lies on the grid already, e.g. of the union of a previous block, is part of the
        // result as it is: the overlay would give it back unchanged (ADR 0057)
        var passed = IsolatedOnGrid(all, grid);
        var oriented = new List<Coordinate[]>();
        for (int i = 0; i < all.Count; i++)
        {
            if (passed[i]) continue;
            oriented.Add(all[i].Shell);
            oriented.AddRange(all[i].Holes);
        }

        // borders shared by neighbours cancel in the sum of windings: they need no noding (ADR 0056)
        var rings = SharedEdges.Cancel(oriented, grid).Select(r => (r, 0, true)).ToList();
        var parts = new List<PolygonPart>();
        if (rings.Count > 0)
        {
            var engine = new OverlayEngine([null, null], grid, [FillRule.Positive, FillRule.Positive], rings);
            parts.AddRange(engine.Areas(h => engine.InsideLeft(h, 0)));
        }

        for (int i = 0; i < all.Count; i++)
        {
            if (passed[i]) parts.Add(all[i].ToPolygonPart());
        }

        return f.CreatePolygon(parts.Select(p => GeometryAccess.Restrict(p, f)).ToArray(), items[0]);
    }

    /// <summary>
    /// The parts whose envelope meets no envelope of another part (closed: touching counts as meeting) and all of whose
    /// coordinates are points of the grid. Below a few parts the check is not worth it.
    /// </summary>
    private static bool[] IsolatedOnGrid(List<Part> parts, GridModel grid)
    {
        var result = new bool[parts.Count];
        if (parts.Count < 3)
        {
            return result;
        }

        var envelopes = new Envelope2D[parts.Count];
        var candidates = new bool[parts.Count];
        for (int i = 0; i < parts.Count; i++)
        {
            envelopes[i] = EnvelopeOf(parts[i].Shell);
            candidates[i] = double.IsFinite(envelopes[i].MinX) && double.IsFinite(envelopes[i].MinY)
                && double.IsFinite(envelopes[i].MaxX) && double.IsFinite(envelopes[i].MaxY);
        }

        var index = new SpatialIndex<int>(Enumerable.Range(0, parts.Count).Where(i => candidates[i]).Select(i => (envelopes[i], i)));
        var found = new List<int>();
        for (int i = 0; i < parts.Count; i++)
        {
            if (!candidates[i]) continue;
            found.Clear();
            index.Query(envelopes[i], found);
            result[i] = found.Count == 1 && OnGrid(parts[i].Shell, grid) && parts[i].Holes.All(h => OnGrid(h, grid));
        }

        return result;
    }

    private static bool OnGrid(Coordinate[] ring, GridModel grid)
    {
        foreach (var c in ring)
        {
            var p = grid.ToCoordinate(grid.Round(c));
            if (p.X != c.X || p.Y != c.Y) return false;
        }

        return true;
    }

    private static Envelope2D EnvelopeOf(Coordinate[] ring)
    {
        double minX = double.PositiveInfinity, minY = double.PositiveInfinity, maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
        foreach (var c in ring)
        {
            minX = Math.Min(minX, c.X);
            minY = Math.Min(minY, c.Y);
            maxX = Math.Max(maxX, c.X);
            maxY = Math.Max(maxY, c.Y);
        }

        return new Envelope2D(minX, minY, maxX, maxY);
    }

    /// <summary>
    /// Segments of two rings that meet only in a vertex both have (exact): a hole touching its shell, or two parts touching, as an
    /// overlay result may have them. Rings oriented by their nesting still give winding 1 inside and 0 outside (ADR 0057).
    /// </summary>
    private static bool TouchAtVertex(Coordinate a, Coordinate b, Coordinate c, Coordinate d)
    {
        // the shared vertex, and the other ends not on the other segment (else they overlap)
        if (Rings.SameXY(a, c)) return !Segments.IsOnSegment(b, c, d) && !Segments.IsOnSegment(d, a, b);
        if (Rings.SameXY(a, d)) return !Segments.IsOnSegment(b, c, d) && !Segments.IsOnSegment(c, a, b);
        if (Rings.SameXY(b, c)) return !Segments.IsOnSegment(a, c, d) && !Segments.IsOnSegment(d, a, b);
        if (Rings.SameXY(b, d)) return !Segments.IsOnSegment(a, c, d) && !Segments.IsOnSegment(c, a, b);
        return false;
    }

    /// <summary>
    /// Whether the rings of the polygon have area and do not cross: no two segments intersect, except neighbours in a ring at their
    /// common vertex and segments of different rings at a vertex of both (exact). Then the nesting of the rings is their even-odd reading.
    /// </summary>
    private static bool HasSimpleRings(IPolygon2D polygon)
    {
        var segments = new List<(Coordinate A, Coordinate B, int Ring, int Index, int Count)>();
        for (int r = 0; r < polygon.RingCount; r++)
        {
            var closed = Rings.Closed(polygon[r]);
            if (closed.Length == 0) continue;
            var ring = new List<Coordinate>(closed.Length);
            foreach (var c in closed)
            {
                if (!double.IsFinite(c.X) || !double.IsFinite(c.Y)) return false;
                if (ring.Count == 0 || !Rings.SameXY(ring[^1], c)) ring.Add(c);
            }

            if (ring.Count < 4 || Rings.IsDegenerate(ring.ToArray())) return false;
            for (int i = 1; i < ring.Count; i++) segments.Add((ring[i - 1], ring[i], r, i - 1, ring.Count - 1));
        }

        // every pair of segments whose envelopes meet, found with an STR index (ADR 0057): a sweep over x with a list of
        // active segments took quadratic time for the long rings of large results
        var envelopes = segments.Select(s => new Envelope2D(Math.Min(s.A.X, s.B.X), Math.Min(s.A.Y, s.B.Y), Math.Max(s.A.X, s.B.X), Math.Max(s.A.Y, s.B.Y))).ToArray();
        var index = new SpatialIndex<int>(envelopes.Select((e, i) => (e, i)));
        var found = new List<int>();
        for (int k = 0; k < segments.Count; k++)
        {
            var s = segments[k];
            found.Clear();
            index.Query(envelopes[k], found);
            foreach (int i in found)
            {
                if (i >= k) continue; // each pair once
                var t = segments[i];
                if (s.Ring == t.Ring && ((s.Index + 1) % s.Count == t.Index || (t.Index + 1) % t.Count == s.Index))
                {
                    // neighbours share one vertex; they must not run back along each other
                    var (first, second) = (s.Index + 1) % s.Count == t.Index ? (s, t) : (t, s);
                    if (Segments.IsOnSegment(second.B, first.A, first.B) || Segments.IsOnSegment(first.A, second.A, second.B)) return false;
                    continue;
                }

                if (Segments.Intersects(s.A, s.B, t.A, t.B) && !(s.Ring != t.Ring && TouchAtVertex(s.A, s.B, t.A, t.B))) return false;
            }
        }

        return true;
    }

    /// <summary>Unites <c>items[start..end)</c> by recursive halving.</summary>
    private static IGeometry2D UnionGroup(List<IGeometry2D> items, int start, int end, int dimension, IGeometryFactory f, double size)
    {
        if (end - start == 1)
        {
            return items[start];
        }

        int middle = start + (end - start) / 2;
        return UnionPair(UnionGroup(items, start, middle, dimension, f, size), UnionGroup(items, middle, end, dimension, f, size), dimension, f, size);
    }

    private static IGeometry2D UnionPair(IGeometry2D a, IGeometry2D b, int dimension, IGeometryFactory f, double size) => dimension switch
    {
        0 => OverlayRunner.Points(OverlayOp.Union, a, b, FillRule.EvenOdd, f, size),
        1 => OverlayRunner.Lines(OverlayOp.Union, a, b, FillRule.EvenOdd, f, size),
        _ => OverlayRunner.Areas(OverlayOp.Union, a, b, FillRule.EvenOdd, f, size),
    };

    /// <summary>A single geometry through the overlay core: valid and normalized.</summary>
    private static IGeometry2D Normalize(IGeometry2D g, int dimension, FillRule fillRule, IGeometryFactory f, double size) => dimension switch
    {
        0 => OverlayRunner.Points(OverlayOp.Union, g, g, fillRule, f, size),
        1 => OverlayRunner.Lines(OverlayOp.Union, g, null, fillRule, f, size),
        _ => OverlayRunner.Areas(OverlayOp.Union, g, null, fillRule, f, size),
    };

    private static IGeometry2D Empty(int dimension, IGeometryFactory f, IGeometry2D? source) => dimension switch
    {
        0 => f.CreateMultiPoint([], source),
        1 => f.CreatePolyline([], source),
        _ => f.CreatePolygon([], source),
    };
}
