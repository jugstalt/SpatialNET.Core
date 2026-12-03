using SpatialNET.Internal.Noding;

namespace SpatialNET.Internal.Overlay;

/// <summary>
/// <see cref="OverlayEngine.Locate"/> for a ring asked many times, e.g. a large shell with thousands of holes (ADR 0057):
/// the segments are kept in horizontal bands, so a point is tested only against the segments of its band. The answer is
/// the same: every segment that can count for a point (crossing its y or touching it) reaches into its band.
/// </summary>
internal sealed class GridRingLocator
{
    private const int SegmentsPerBand = 8;

    private readonly GridPoint[] _ring;
    private readonly long _minY, _maxY;
    private readonly double _bandHeight;
    private readonly int[][] _bands;

    public GridRingLocator(GridPoint[] closed)
    {
        _ring = closed;
        _minY = long.MaxValue;
        _maxY = long.MinValue;
        foreach (var p in closed)
        {
            _minY = Math.Min(_minY, p.Y);
            _maxY = Math.Max(_maxY, p.Y);
        }

        int segments = Math.Max(0, closed.Length - 1);
        int count = Math.Max(1, segments / SegmentsPerBand);
        _bandHeight = Math.Max(1.0, ((double)_maxY - _minY + 1) / count);
        var lists = new List<int>[count];
        for (int i = 1; i < closed.Length; i++)
        {
            int from = Band(Math.Min(closed[i - 1].Y, closed[i].Y)), to = Band(Math.Max(closed[i - 1].Y, closed[i].Y));
            for (int b = from; b <= to; b++)
            {
                (lists[b] ??= []).Add(i);
            }
        }

        _bands = lists.Select(l => l?.ToArray() ?? []).ToArray();
    }

    private int Band(long y) => (int)Math.Clamp(Math.Floor((y - (double)_minY) / _bandHeight), 0, _bands is null ? int.MaxValue : _bands.Length - 1);

    /// <summary>0 outside, 1 boundary, 2 inside – exact, as <see cref="OverlayEngine.Locate"/>.</summary>
    public int Locate(GridPoint p)
    {
        if (p.Y < _minY || p.Y > _maxY)
        {
            return 0;
        }

        bool inside = false;
        foreach (int i in _bands[Math.Min(Band(p.Y), _bands.Length - 1)])
        {
            var a = _ring[i - 1];
            var b = _ring[i];
            int o = GridPoint.Orient(a, b, p);
            if (o == 0 && p.X >= Math.Min(a.X, b.X) && p.X <= Math.Max(a.X, b.X) && p.Y >= Math.Min(a.Y, b.Y) && p.Y <= Math.Max(a.Y, b.Y))
            {
                return 1;
            }

            var (lo, hi) = a.Y <= b.Y ? (a, b) : (b, a);
            if (lo.Y <= p.Y && hi.Y > p.Y && GridPoint.Orient(lo, hi, p) < 0) inside = !inside;
        }

        return inside ? 2 : 0;
    }
}
