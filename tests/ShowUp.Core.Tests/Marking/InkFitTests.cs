using AwesomeAssertions;
using ShowUp.Core.Marking;

namespace ShowUp.Core.Tests.Marking;

[TestClass]
public sealed class InkFitTests
{
    [TestMethod]
    public void ToSquare_WideInk_KeepsItsShape()
    {
        var (width, height) = Size(InkFit.ToSquare([Stroke((0.2f, 0.4f), (1.8f, 0.8f)), Stroke((1.8f, 0.4f), (0.2f, 0.8f))]));

        width.Should().BeApproximately(0.84f, 0.001f);
        (width / height).Should().BeApproximately(4, 0.001f);
    }

    [TestMethod]
    [DataRow(0f, 0f, 0.1f, 0.3f)]
    [DataRow(0.9f, 0.1f, 2.4f, 1f)]
    [DataRow(0.5f, 0f, 0.5f, 1f)]
    public void ToSquare_AnyInk_IsCentredAndInside(float x1, float y1, float x2, float y2)
    {
        var points = InkFit.ToSquare([Stroke((x1, y1), (x2, y2))]).SelectMany(s => s.Points).ToList();

        points.Should().OnlyContain(p => p.X >= 0.0799f && p.X <= 0.9201f && p.Y >= 0.0799f && p.Y <= 0.9201f);
        ((points.Min(p => p.X) + points.Max(p => p.X)) / 2).Should().BeApproximately(0.5f, 0.001f);
        ((points.Min(p => p.Y) + points.Max(p => p.Y)) / 2).Should().BeApproximately(0.5f, 0.001f);
    }

    [TestMethod]
    public void ToSquare_SingleDot_DoesNotDivideByZero() =>
        InkFit.ToSquare([Stroke((1.4f, 0.2f))]).Single().Points.Should().Equal(new InkPoint(0.5f, 0.5f));

    [TestMethod]
    public void ToSquare_NoInk_IsNoInk() => InkFit.ToSquare([]).Should().BeEmpty();

    private static InkStroke Stroke(params (float X, float Y)[] points) => new([.. points.Select(p => new InkPoint(p.X, p.Y))]);

    private static (float Width, float Height) Size(IReadOnlyList<InkStroke> strokes)
    {
        var points = strokes.SelectMany(s => s.Points).ToList();
        return (points.Max(p => p.X) - points.Min(p => p.X), points.Max(p => p.Y) - points.Min(p => p.Y));
    }
}
