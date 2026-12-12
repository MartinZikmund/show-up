namespace ShowUp.Core.Marking;

/// <summary>How thick the marker draws, for drawn ink and the generated X alike. Applied at render time; stored ink is unchanged.</summary>
public enum PenThickness
{
    Thin,
    Medium,
    Thick,
}

public static class PenThicknessExtensions
{
    /// <summary>The multiplier on the base width; <see cref="PenThickness.Medium"/> is the width the app always had.</summary>
    public static double Scale(this PenThickness thickness) => thickness switch
    {
        PenThickness.Thin => 0.45,
        PenThickness.Thick => 1.5,
        _ => 1,
    };
}
