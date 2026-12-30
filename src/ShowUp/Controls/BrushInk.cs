using Microsoft.UI.Xaml.Shapes;
using ShowUp.Core.Marking;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace ShowUp.Controls;

/// <summary>Draws one <see cref="BrushStroke"/> as a single <see cref="Path"/>, whatever its number of bristles.</summary>
internal static class BrushInk
{
    public static Path CreatePath() => new()
    {
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round,
    };

    public static void Draw(Path path, IReadOnlyList<InkPath> bristles, double thickness, int count)
    {
        if (bristles is [{ IsDot: true } dot])
        {
            // A line without length draws nothing on some heads
            path.StrokeThickness = thickness;
            path.Data = new LineGeometry { StartPoint = dot.Start, EndPoint = new(dot.Start.X + 0.5, dot.Start.Y) };
            return;
        }

        PathGeometry geometry = new();
        foreach (var bristle in bristles)
        {
            PointCollection points = [];
            foreach (var (control, end) in bristle.Curves)
            {
                points.Add(control);
                points.Add(end);
            }

            PathFigure figure = new() { StartPoint = bristle.Start, IsClosed = false, IsFilled = false };
            figure.Segments.Add(new PolyQuadraticBezierSegment { Points = points });
            figure.Segments.Add(new LineSegment { Point = bristle.End });
            geometry.Figures.Add(figure);
        }

        path.StrokeThickness = BrushStroke.BristleWidth(thickness, count);
        path.Data = geometry;
    }
}
