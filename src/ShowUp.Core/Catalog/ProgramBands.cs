namespace ShowUp.Core.Catalog;

/// <summary>Average minutes per training day.</summary>
public enum LengthBand
{
    UpTo20,
    From21To30,
    From31To45,
    Over45,
}

/// <summary>Weeks of the longest track; a started week counts as a whole one.</summary>
public enum DurationBand
{
    UpTo4Weeks,
    From5To8Weeks,
    From9To12Weeks,
    Over12Weeks,
}

public static class ProgramBands
{
    public static LengthBand Length(int minutes) => minutes switch
    {
        <= 20 => LengthBand.UpTo20,
        <= 30 => LengthBand.From21To30,
        <= 45 => LengthBand.From31To45,
        _ => LengthBand.Over45,
    };

    public static DurationBand Duration(int days) => days switch
    {
        <= 4 * 7 => DurationBand.UpTo4Weeks,
        <= 8 * 7 => DurationBand.From5To8Weeks,
        <= 12 * 7 => DurationBand.From9To12Weeks,
        _ => DurationBand.Over12Weeks,
    };
}
