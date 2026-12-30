namespace ShowUp.Core.Marking;

/// <summary>Moves ink drawn anywhere on a wide photo into the unit square a calendar day shows.</summary>
public static class InkFit
{
    /// <summary>How much of the square the longer side of the ink takes.</summary>
    public const float LongerSide = 0.84f;

    /// <summary>Scales evenly, so a wide cross stays a wide cross, and centres it.</summary>
    public static IReadOnlyList<InkStroke> ToSquare(IReadOnlyList<InkStroke> strokes)
    {
        ArgumentNullException.ThrowIfNull(strokes);

        var points = strokes.SelectMany(s => s.Points).ToList();
        if (points.Count == 0)
        {
            return strokes;
        }

        float minX = points.Min(p => p.X), maxX = points.Max(p => p.X);
        float minY = points.Min(p => p.Y), maxY = points.Max(p => p.Y);
        var longer = Math.Max(maxX - minX, maxY - minY);
        var scale = longer > 0 ? LongerSide / longer : 0;
        float centerX = (minX + maxX) / 2, centerY = (minY + maxY) / 2;

        return [.. strokes.Select(s => new InkStroke([.. s.Points.Select(p => new InkPoint(0.5f + (p.X - centerX) * scale, 0.5f + (p.Y - centerY) * scale))]))];
    }
}
