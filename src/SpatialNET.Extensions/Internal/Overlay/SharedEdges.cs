using SpatialNET.Internal.Noding;

namespace SpatialNET.Internal.Overlay;

/// <summary>
/// Removes edges that cancel out of a sum of windings before the overlay (ADR 0056): a segment A→B of one oriented
/// ring and B→A of another contribute nothing to the winding number anywhere. Neighbouring polygons of a coverage
/// (parcels, land use) share their borders this way, so most of their segments go before the costly noding.
/// </summary>
/// <remarks>
/// The segments are compared on the grid of the overlay; what is left is chained into closed paths again, which
/// may touch themselves: the overlay reads them by their winding like the raw rings of the buffer (ADR 0006).
/// Each remaining point keeps the first original coordinate that rounds to it, with its Z and M.
/// </remarks>
internal static class SharedEdges
{
    /// <summary>
    /// The rings with the opposite segment pairs taken out, or <paramref name="rings"/> itself when no pair cancels.
    /// </summary>
    /// <param name="rings">Closed, oriented rings whose windings add up (shells counter-clockwise, holes clockwise).</param>
    /// <param name="grid">The grid of the overlay that follows.</param>
    public static List<Coordinate[]> Cancel(List<Coordinate[]> rings, GridModel grid)
    {
        // net multiplicity per undirected segment: + for the direction from the smaller to the larger point
        var net = new Dictionary<(GridPoint, GridPoint), int>();
        var order = new List<(GridPoint, GridPoint)>();
        var original = new Dictionary<GridPoint, Coordinate>();
        long segments = 0;

        foreach (var ring in rings)
        {
            GridPoint? previous = null;
            foreach (var c in ring)
            {
                var p = grid.Round(c);
                original.TryAdd(p, c);
                if (previous is { } q && q != p)
                {
                    var forward = q.CompareTo(p) < 0;
                    var key = forward ? (q, p) : (p, q);
                    if (net.TryGetValue(key, out var count))
                    {
                        net[key] = count + (forward ? 1 : -1);
                    }
                    else
                    {
                        net[key] = forward ? 1 : -1;
                        order.Add(key);
                    }

                    segments++;
                }

                previous = p;
            }
        }

        long remaining = 0;
        foreach (var count in net.Values) remaining += Math.Abs(count);
        if (remaining == segments)
        {
            return rings; // nothing cancels: leave the input as it is
        }

        // the remaining directed segments; every point has as many going out as coming in
        var outgoing = new Dictionary<GridPoint, Stack<GridPoint>>();
        var starts = new List<GridPoint>();
        foreach (var key in order)
        {
            var count = net[key];
            if (count == 0) continue;
            var (from, to) = count > 0 ? key : (key.Item2, key.Item1);
            if (!outgoing.TryGetValue(from, out var targets))
            {
                outgoing[from] = targets = new Stack<GridPoint>();
            }

            for (int i = 0; i < Math.Abs(count); i++)
            {
                targets.Push(to);
                starts.Add(from);
            }
        }

        // walk closed paths: from a point with segments left, follow unused segments until it is reached again
        var result = new List<Coordinate[]>();
        var path = new List<Coordinate>();
        foreach (var start in starts)
        {
            if (outgoing[start].Count == 0) continue;
            path.Clear();
            path.Add(original[start]);
            var current = start;
            do
            {
                var next = outgoing[current].Pop();
                path.Add(original[next]);
                current = next;
            }
            while (current != start);

            if (path.Count >= 4)
            {
                result.Add([.. path]);
            }
        }

        return result;
    }
}
