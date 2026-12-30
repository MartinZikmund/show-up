using Windows.UI;

namespace ShowUp.Core.Marking;

/// <summary>Maps a <see cref="MarkerColor"/> to its ink in the light and the dark theme.</summary>
public static class MarkerPalette
{
    /// <summary>A Windows card over the page, the light theme's marker backdrop.</summary>
    public static readonly Color LightCell = Color.FromArgb(255, 0xFB, 0xFB, 0xFB);

    /// <summary>A Windows card over the page, the dark theme's marker backdrop.</summary>
    public static readonly Color DarkCell = Color.FromArgb(255, 0x2B, 0x2B, 0x2B);

    public static (Color Light, Color Dark) Resolve(MarkerColor color) => color switch
    {
        MarkerColor.Red => (Rgb(0xD9372B), Rgb(0xFF6B5E)),
        MarkerColor.Blue => (Rgb(0x2457C5), Rgb(0x7FA6FF)),
        MarkerColor.Green => (Rgb(0x1D8F4E), Rgb(0x5FD08E)),
        MarkerColor.Purple => (Rgb(0x7B3FC4), Rgb(0xC29BFF)),
        MarkerColor.Orange => (Rgb(0xE06A12), Rgb(0xFFA45C)),
        MarkerColor.Contrast => (Rgb(0x1F1F1F), Rgb(0xF3EFE4)),
        _ => (Rgb(0xD9372B), Rgb(0xF3EFE4)),
    };

    private static Color Rgb(int rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
