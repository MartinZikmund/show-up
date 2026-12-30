using AwesomeAssertions;
using ShowUp.Core.Marking;
using Windows.Foundation;

namespace ShowUp.Core.Tests.Marking;

[TestClass]
public sealed class BrushStrokeTests
{
    private const double Thickness = 20;

    private static readonly InkStroke _line = new([new(0.1f, 0.5f), new(0.5f, 0.5f), new(0.9f, 0.5f)]);

    [TestMethod]
    public void Bristles_SameSeed_IsTheSameStroke()
    {
        var first = Points(BrushStroke.Bristles(_line, 200, 100, Thickness, 15, 7));

        Points(BrushStroke.Bristles(_line, 200, 100, Thickness, 15, 7)).Should().Equal(first);
        Points(BrushStroke.Bristles(_line, 200, 100, Thickness, 15, 8)).Should().NotEqual(first);
    }

    [TestMethod]
    [DataRow(6)]
    [DataRow(15)]
    public void Bristles_AnyWidth_StayWithinTheThickness(int count)
    {
        var bristles = BrushStroke.Bristles(_line, 200, 100, Thickness, count, 7);

        bristles.Should().HaveCount(count);
        Points(bristles).Should().OnlyContain(p => Math.Abs(p.Y - 50) <= Thickness / 2);
    }

    [TestMethod]
    public void Bristles_CoverTheWholeWidth()
    {
        var starts = BrushStroke.Bristles(_line, 200, 100, Thickness, 15, 7).Select(b => b.Start.Y).ToList();

        (starts.Max() - starts.Min()).Should().BeGreaterThan(Thickness * 0.7);
    }

    [TestMethod]
    public void Bristles_EndUnevenly_LikeADryBrush() =>
        BrushStroke.Bristles(_line, 200, 100, Thickness, 15, 7).Select(b => Math.Round(b.End.X)).Distinct().Should().HaveCountGreaterThan(3);

    [TestMethod]
    public void Bristles_Tap_IsOneDot() =>
        BrushStroke.Bristles(new([new(0.5f, 0.5f)]), 200, 100, Thickness, 15, 7).Should().ContainSingle().Which.IsDot.Should().BeTrue();

    [TestMethod]
    public void Bristles_NoPoints_IsNothing() =>
        BrushStroke.Bristles(new([]), 200, 100, Thickness, 15, 7).Should().BeEmpty();

    [TestMethod]
    public void Bristles_RepeatedPoints_StayFinite() =>
        Points(BrushStroke.Bristles(new([new(0.2f, 0.2f), new(0.2f, 0.2f), new(0.8f, 0.8f)]), 100, 100, Thickness, 6, 1))
            .Should().OnlyContain(p => double.IsFinite(p.X) && double.IsFinite(p.Y));

    [TestMethod]
    public void Bristles_GeneratedStroke_FollowsItsCurve()
    {
        MarkerStroke stroke = new(new(10, 10), new(60, 40), new(90, 90));

        var bristles = BrushStroke.Bristles(stroke, Thickness, 6, 1);

        bristles.Should().HaveCount(6);
        bristles.Average(b => b.Start.X).Should().BeApproximately(10, 4);
        bristles.Average(b => b.End.X).Should().BeApproximately(90, 8);
    }

    [TestMethod]
    public void Bristles_CrowdedPoints_AreThinnedOut()
    {
        InkStroke crowded = new([.. Enumerable.Range(0, 400).Select(i => new InkPoint(0.1f + (i * 0.002f), 0.5f))]);

        BrushStroke.Bristles(crowded, 200, 100, Thickness, 6, 1)[0].Curves.Count.Should().BeLessThan(60);
    }

    [TestMethod]
    [DataRow(100, 100, 1, 13)]
    [DataRow(900, 400, 1, 52)]
    [DataRow(40, 40, 1, 7.488)]
    [DataRow(100, 100, 0.45, 5.85)]
    public void ThicknessFor_FollowsTheShorterSideAndThePen(double width, double height, double pen, double expected) =>
        BrushStroke.ThicknessFor(width, height, pen).Should().BeApproximately(expected, 0.001);

    [TestMethod]
    [DataRow(136, 6)]
    [DataRow(280, 15)]
    public void CountFor_ADay_UsesFewerBristlesThanAPhoto(double side, int expected) =>
        BrushStroke.CountFor(side, side).Should().Be(expected);

    private static List<Point> Points(IEnumerable<InkPath> paths) =>
        [.. paths.SelectMany(p => p.Curves.SelectMany(c => new[] { c.Control, c.End }).Prepend(p.Start).Append(p.End))];
}
