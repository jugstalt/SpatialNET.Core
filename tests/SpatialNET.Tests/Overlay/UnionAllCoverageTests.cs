using SpatialNET.Imp;
using System.Diagnostics;

namespace SpatialNET.Tests.Overlay;

/// <summary>
/// <c>UnionAll</c> of polygons that share their borders (ADR 0056): opposite segments cancel before the overlay, the
/// result stays that of the overlay of all rings. Also unions with thousands of separate parts.
/// </summary>
public class UnionAllCoverageTests
{
    private static readonly IGeometryFactory F = ImpGeometryFactory.Instance;

    private static IPolygon2D Rectangle(double x, double y, double width, double height, bool clockwise = false)
    {
        var ring = new Coordinate[] { new(x, y), new(x + width, y), new(x + width, y + height), new(x, y + height), new(x, y) };
        return F.CreatePolygon([new PolygonPart(clockwise ? ring.Reverse().ToArray() : ring)], null);
    }

    private static IPolygon2D Square(double x, double y, bool clockwise = false) => Rectangle(x, y, 10, 10, clockwise);

    [Fact]
    public void A_grid_of_squares_becomes_one_polygon_without_holes()
    {
        // either orientation: the rings are oriented before the borders cancel
        var squares = Enumerable.Range(0, 900).Select(i => Square(i % 30 * 10, i / 30 * 10, clockwise: i % 3 == 0)).ToList();

        var result = squares.UnionAll(factory: F);

        Assert.True(result.IsValid());
        Assert.Equal(90_000, result.Area(), 6);
        var part = Assert.Single(Internal.PolygonStructure.Build(result));
        Assert.Empty(part.Holes);
    }

    [Fact]
    public void Squares_around_a_gap_keep_it_as_hole_and_a_square_in_the_gap_closes_it()
    {
        var ring = Enumerable.Range(0, 9).Where(i => i != 4).Select(i => Square(i % 3 * 10, i / 3 * 10)).ToList();

        var withHole = ring.UnionAll(factory: F);
        var closed = ring.Append(Square(10, 10)).UnionAll(factory: F);

        Assert.Equal(800, withHole.Area(), 6);
        Assert.Single(Assert.Single(Internal.PolygonStructure.Build(withHole)).Holes);
        Assert.Equal(900, closed.Area(), 6);
        Assert.Empty(Assert.Single(Internal.PolygonStructure.Build(closed)).Holes);
    }

    [Fact]
    public void A_polygon_with_a_hole_and_the_polygon_filling_it_become_solid()
    {
        var outer = new Coordinate[] { new(0, 0), new(30, 0), new(30, 30), new(0, 30), new(0, 0) };
        var hole = new Coordinate[] { new(10, 10), new(10, 20), new(20, 20), new(20, 10), new(10, 10) };
        var frame = F.CreatePolygon([new PolygonPart(outer, new ReadOnlyMemory<Coordinate>[] { hole })], null);

        var result = new[] { frame, Square(10, 10) }.UnionAll(factory: F);

        Assert.True(result.IsValid());
        Assert.Equal(900, result.Area(), 6);
        Assert.Empty(Assert.Single(Internal.PolygonStructure.Build(result)).Holes);
    }

    [Fact]
    public void Borders_that_dont_match_exactly_go_through_the_overlay()
    {
        // a T junction: the right edge of the first square has no vertex where the two halves on its right meet;
        // a gap of a millimetre; and the same square twice
        var tJunction = new[] { Square(0, 0), Rectangle(10, 0, 10, 5), Rectangle(10, 5, 10, 5) }.UnionAll(factory: F);
        var gap = new[] { Square(0, 0), Square(10.001, 0) }.UnionAll(factory: F);
        var twice = new[] { Square(0, 0), Square(0, 0), Square(10, 0) }.UnionAll(factory: F);

        Assert.True(tJunction.IsValid());
        Assert.Equal(200, tJunction.Area(), 6);
        Assert.Single(Internal.PolygonStructure.Build(tJunction));
        Assert.Equal(2, Internal.PolygonStructure.Build(gap).Count);
        Assert.Equal(200, twice.Area(), 6);
        Assert.Single(Internal.PolygonStructure.Build(twice));
    }

    [Fact]
    public void Shared_borders_give_the_same_union_as_the_fold_of_union()
    {
        var random = new Random(4711);
        // a coverage of rectangles of different sizes in columns, with some rectangles left out
        var pieces = new List<IPolygon2D>();
        for (var column = 0; column < 12; column++)
        {
            double y = 0;
            while (y < 100)
            {
                var height = Math.Min(100 - y, 3 + random.Next(15));
                if (random.Next(5) > 0)
                {
                    pieces.Add(Rectangle(column * 10, y, 10, height, clockwise: random.Next(2) == 0));
                }
                y += height;
            }
        }

        var all = pieces.UnionAll(factory: F);
        var fold = pieces.Skip(1).Aggregate((IGeometry2D)pieces[0], (acc, p) => acc.Union(p, factory: F));

        Assert.True(all.IsValid());
        Assert.Equal(fold.Area(), all.Area(), 6);
        Assert.Equal(Internal.PolygonStructure.Build((IPolygon2D)fold).Count, Internal.PolygonStructure.Build(all).Count);
    }

    [Fact]
    public void Thousands_of_separate_parts_are_united_quickly()
    {
        // e.g. the buildings of a district: nothing merges, the union has a part per input
        var squares = Enumerable.Range(0, 5000).Select(i => Rectangle(i % 100 * 20, i / 100 * 20, 10, 10)).ToList();
        var watch = Stopwatch.StartNew();

        var result = squares.UnionAll(factory: F);
        var again = new[] { result, Rectangle(5000, 5000, 1, 1) }.UnionAll(factory: F);

        Assert.Equal(5000, Internal.PolygonStructure.Build(result).Count);
        Assert.Equal(5001, Internal.PolygonStructure.Build(again).Count);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"took {watch.Elapsed}");
    }
}
