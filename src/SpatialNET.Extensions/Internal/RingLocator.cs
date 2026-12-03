namespace SpatialNET.Internal;

/// <summary>
/// <see cref="Rings.Locate"/> for a ring asked many times, e.g. a large shell with thousands of holes (ADR 0057): the
/// segments are kept in horizontal bands, so a point is tested only against the segments of its band. The answer is the
/// same: every segment that can count for a point (crossing its y or holding it) reaches into its band.
/// </summary>
internal sealed class RingLocator
{
    private const int SegmentsPerBand = 8;

    private readonly Coordinate[] _ring;
    private readonly double _minY, _maxY, _bandHeight;
    private readonly int[][] _bands;

    public RingLocator(Coordinate[] closed)
    {
        _ring = closed;
        _minY = double.PositiveInfinity;
        _maxY = double.NegativeInfinity;
        foreach (var c in closed)
        {
            _minY = Math.Min(_minY, c.Y);
            _maxY = Math.Max(_maxY, c.Y);
        }

        int count = Math.Max(1, Math.Max(0, closed.Length - 1) / SegmentsPerBand);
        _bandHeight = (_maxY - _minY) / count;
        var lists = new List<int>[count];
        for (int i = 1; i < closed.Length; i++)
        {
            int from = Band(Math.Min(closed[i - 1].Y, closed[i].Y), count), to = Band(Math.Max(closed[i - 1].Y, closed[i].Y), count);
            for (int b = from; b <= to; b++)
            {
                (lists[b] ??= []).Add(i);
            }
        }

        _bands = lists.Select(l => l?.ToArray() ?? []).ToArray();
    }

    /// <summary>Usable: finite coordinates and some height (else the plain loop).</summary>
    public static bool Suits(Coordinate[] closed) => closed.Length > 64 && closed.All(c => double.IsFinite(c.X) && double.IsFinite(c.Y));

    private int Band(double y, int count)
        => _bandHeight > 0 ? (int)Math.Clamp(Math.Floor((y - _minY) / _bandHeight), 0, count - 1) : 0;

    public Location Locate(Coordinate p)
    {
        if (!(p.Y >= _minY && p.Y <= _maxY))
        {
            return Location.Outside;
        }

        bool inside = false;
        foreach (int i in _bands[Band(p.Y, _bands.Length)])
        {
            var a = _ring[i - 1];
            var b = _ring[i];
            if (Segments.IsOnSegment(p, a, b))
            {
                return Location.Boundary;
            }

            var (lo, hi) = a.Y <= b.Y ? (a, b) : (b, a);
            if (lo.Y <= p.Y && hi.Y > p.Y && Noding.Orientation.Orient2D(lo, hi, p) < 0)
            {
                inside = !inside;
            }
        }

        return inside ? Location.Inside : Location.Outside;
    }
}
