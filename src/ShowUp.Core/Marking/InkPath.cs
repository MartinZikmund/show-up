using Windows.Foundation;

namespace ShowUp.Core.Marking;

/// <summary>A smoothed ink stroke in pixels: a start point, then quadratic segments, ending in a straight line.</summary>
public sealed record InkPath(Point Start, IReadOnlyList<(Point Control, Point End)> Curves, Point End)
{
    /// <summary>A tap: one point, so the view paints a dab instead.</summary>
    public bool IsDot => Curves.Count == 0 && Start == End;
}
