using Windows.Foundation;

namespace ShowUp.Core.Marking;

/// <summary>Splits an ink stroke into side-by-side bristle lines, so it reads as paint instead of a marker line.</summary>
public static class BrushStroke
{
    // A line is this much wider than its share, so the middle closes up and only the ends look dry
    private const double Overlap = 1.2;
    private const double MaxDryStart = 0.04;
    private const double MaxDryEnd = 0.10;

    // Closer points than this share of the thickness only make the bristles jitter
    private const double PointSpacing = 0.25;
    private const double ThicknessRatio = 0.13;
    private const double SmallestCell = 57.6;
    private const double LargestDay = 200;
    private const int CurveSamples = 9;

    public static double ThicknessFor(double width, double height, double penScale) =>
        Math.Max(SmallestCell, Math.Min(width, height)) * ThicknessRatio * penScale;

    /// <summary>A day is small and there can be ninety of them; a photo shows every bristle.</summary>
    public static int CountFor(double width, double height) => Math.Min(width, height) < LargestDay ? 6 : 15;

    /// <summary>The pen width to draw each bristle with.</summary>
    public static double BristleWidth(double thickness, int count) => thickness / count * Overlap;

    /// <summary>Bristles in pixels, all within <paramref name="thickness"/>. The same seed gives the same stroke. A tap is one dot.</summary>
    public static IReadOnlyList<InkPath> Bristles(InkStroke stroke, double width, double height, double thickness, int count, int seed)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        return Bristles(stroke.Points.Select(p => new Point(p.X * width, p.Y * height)), thickness, count, seed);
    }

    /// <summary>The same for a generated stroke, which already is in pixels.</summary>
    public static IReadOnlyList<InkPath> Bristles(MarkerStroke stroke, double thickness, int count, int seed) =>
        Bristles(Enumerable.Range(0, CurveSamples).Select(i => stroke.PointAt(i / (CurveSamples - 1.0))), thickness, count, seed);

    private static IReadOnlyList<InkPath> Bristles(IEnumerable<Point> source, double thickness, int count, int seed)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        var points = Thin(source, thickness * PointSpacing);
        if (points.Count == 0)
        {
            return [];
        }

        if (points.Count == 1)
        {
            return [new(points[0], [], points[0])];
        }

        var normals = Normals(points);
        var lengths = Lengths(points);
        var reach = (thickness - BristleWidth(thickness, count)) / 2;
        var random = Random(seed);
        var result = new InkPath[count];
        for (var i = 0; i < count; i++)
        {
            // -1..1 across the brush, nudged so the lines aren't evenly spaced
            var side = count == 1 ? 0 : (2.0 * i / (count - 1)) - 1;
            var offset = Math.Clamp(side + ((random() - 0.5) / count), -1, 1) * reach;

            // The edges of a brush run dry first
            var dryness = 0.35 + (0.65 * Math.Abs(side));
            var from = lengths[^1] * MaxDryStart * dryness * random();
            var to = lengths[^1] * (1 - (MaxDryEnd * dryness * random()));
            result[i] = Line(points, normals, lengths, offset, from, to);
        }

        return result;
    }

    private static InkPath Line(List<Point> points, Point[] normals, double[] lengths, double offset, double from, double to)
    {
        List<Point> line = [At(points, normals, lengths, offset, from)];
        for (var k = 1; k < points.Count - 1; k++)
        {
            if (lengths[k] > from && lengths[k] < to)
            {
                line.Add(new(points[k].X + (normals[k].X * offset), points[k].Y + (normals[k].Y * offset)));
            }
        }

        line.Add(At(points, normals, lengths, offset, to));

        var curves = new (Point, Point)[line.Count - 2];
        for (var k = 1; k < line.Count - 1; k++)
        {
            curves[k - 1] = (line[k], new((line[k].X + line[k + 1].X) / 2, (line[k].Y + line[k + 1].Y) / 2));
        }

        return new(line[0], curves, line[^1]);
    }

    private static Point At(List<Point> points, Point[] normals, double[] lengths, double offset, double distance)
    {
        var k = 1;
        while (k < points.Count - 1 && lengths[k] < distance)
        {
            k++;
        }

        var t = Math.Clamp((distance - lengths[k - 1]) / (lengths[k] - lengths[k - 1]), 0, 1);
        var (a, b, n, m) = (points[k - 1], points[k], normals[k - 1], normals[k]);
        return new(
            a.X + ((b.X - a.X) * t) + ((n.X + ((m.X - n.X) * t)) * offset),
            a.Y + ((b.Y - a.Y) * t) + ((n.Y + ((m.Y - n.Y) * t)) * offset));
    }

    // Keeps both ends, whatever their distance
    private static List<Point> Thin(IEnumerable<Point> source, double spacing)
    {
        List<Point> points = [];
        Point last = default;
        foreach (var point in source)
        {
            last = point;
            if (points.Count == 0 || Distance(point, points[^1]) >= spacing)
            {
                points.Add(point);
            }
        }

        if (points.Count > 0 && last != points[^1])
        {
            points.Add(last);
        }

        return points;
    }

    private static double Distance(Point a, Point b) => Math.Sqrt(((b.X - a.X) * (b.X - a.X)) + ((b.Y - a.Y) * (b.Y - a.Y)));

    // Sideways direction at each point, from its neighbours
    private static Point[] Normals(List<Point> points)
    {
        var normals = new Point[points.Count];
        for (var k = 0; k < points.Count; k++)
        {
            var a = points[Math.Max(0, k - 1)];
            var b = points[Math.Min(points.Count - 1, k + 1)];
            double dx = b.X - a.X, dy = b.Y - a.Y;
            var length = Math.Sqrt((dx * dx) + (dy * dy));

            // Straight back on itself: keep the previous direction
            normals[k] = length > 0 ? new(-dy / length, dx / length) : k > 0 ? normals[k - 1] : new(0, 1);
        }

        return normals;
    }

    private static double[] Lengths(List<Point> points)
    {
        var lengths = new double[points.Count];
        for (var k = 1; k < points.Count; k++)
        {
            lengths[k] = lengths[k - 1] + Distance(points[k - 1], points[k]);
        }

        return lengths;
    }

    // Same generator as MarkerGeometry: identical on every platform
    private static Func<double> Random(int seed)
    {
        var s = ((long)(seed & int.MaxValue) * 9301) + 49297;
        return () =>
        {
            s = ((s * 9301) + 49297) % 233280;
            return s / 233280.0;
        };
    }
}
