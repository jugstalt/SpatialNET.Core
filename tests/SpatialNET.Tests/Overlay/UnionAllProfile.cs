using SpatialNET.Imp;
using SpatialNET.Internal;
using SpatialNET.Internal.Noding;
using SpatialNET.Internal.Overlay;
using System.Diagnostics;
using Xunit.Abstractions;

namespace SpatialNET.Tests.Overlay;

/// <summary>Where the time of a large union of results goes; runs only with SPATIALNET_PROFILE=1.</summary>
public class UnionAllProfile(ITestOutputHelper output)
{
    private static readonly IGeometryFactory F = ImpGeometryFactory.Instance;

    [Fact]
    public void Steps_of_a_union_of_two_large_results()
    {
        if (Environment.GetEnvironmentVariable("SPATIALNET_PROFILE") != "1")
        {
            return;
        }
        const double grid = 1e-6;
        IPolygon2D Rect(double x, double y, double w, double h)
            => F.CreatePolygon([new PolygonPart(new Coordinate[] { new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h), new(x, y) })], null);

        // parcels: 2 columns of 100 x 100 rectangles with 32 vertices, every third left out, then each column united
        var random = new Random(1);
        IPolygon2D Column(double x0) => Enumerable.Range(0, 20000).Where(i => i % 3 != 0)
            .Select(i => Rect(x0 + i % 100 * 10 + random.NextDouble() * 0.001, i / 100 * 10, 10, 10)).UnionAll(factory: F, gridSize: grid);
        var watch = Stopwatch.StartNew();
        var a = Column(0);
        var b = Column(1000);
        output.WriteLine($"inputs {watch.Elapsed.TotalSeconds:N1} s, rings {a.RingCount:N0} + {b.RingCount:N0}");

        var g = new GridModel(grid);
        watch.Restart();
        var simple = new[] { a, b }.All(p => (bool)typeof(Overlays).GetMethod("HasSimpleRings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.Invoke(null, [p])!);
        output.WriteLine($"HasSimpleRings {watch.Elapsed.TotalSeconds:N2} s ({simple})");
        watch.Restart();
        var parts = PolygonStructure.Build(a).Concat(PolygonStructure.Build(b)).ToList();
        output.WriteLine($"Build {watch.Elapsed.TotalSeconds:N2} s, {parts.Count:N0} parts");
        watch.Restart();
        var rings = parts.SelectMany(p => p.Holes.Prepend(p.Shell)).ToList();
        var remaining = SharedEdges.Cancel(rings, g);
        output.WriteLine($"Cancel {watch.Elapsed.TotalSeconds:N2} s, {rings.Count:N0} rings -> {remaining.Count:N0}");
        watch.Restart();
        var engine = new OverlayEngine([null, null], g, [FillRule.Positive, FillRule.Positive], remaining.Select(r => (r, 0, true)).ToList());
        output.WriteLine($"Overlay engine {watch.Elapsed.TotalSeconds:N2} s");
        watch.Restart();
        var areas = engine.Areas(h => engine.InsideLeft(h, 0));
        output.WriteLine($"Areas {watch.Elapsed.TotalSeconds:N2} s, {areas.Count:N0} parts");
        watch.Restart();
        var union = new[] { a, b }.UnionAll(factory: F, gridSize: grid);
        output.WriteLine($"UnionAll {watch.Elapsed.TotalSeconds:N2} s");
    }
}
