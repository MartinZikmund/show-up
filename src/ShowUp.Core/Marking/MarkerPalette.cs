using Windows.UI;

namespace ShowUp.Core.Marking;

/// <summary>Maps a <see cref="MarkerColor"/> to its ink in the light and the dark theme.</summary>
public static class MarkerPalette
{
    /// <summary>A Windows card over the page, the light theme's marker backdrop.</summary>
    public static readonly Color LightCell = Color.FromArgb(255, 0xFB, 0xFB, 0xFB);

    /// <summary>A Windows card over the page, the dark theme's marker backdrop.</summary>
    public static readonly Color DarkCell = Color.FromArgb(255, 0x2B, 0x2B, 0x2B);

    // The house dust: chalk tinted toward the card, so the halo never reads as a grey rim.
    private static readonly Color AutoDarkBleed = Color.FromArgb(255, 0x6B, 0x6F, 0x72);
    private const double DarkBleedMix = 0.28;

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

    /// <summary>The wider under-stroke: the ink itself in light, a card-tinted dust in dark.</summary>
    public static (Color Light, Color Dark) ResolveBleed(MarkerColor color)
    {
        var (light, dark) = Resolve(color);
        return (light, color == MarkerColor.Auto ? AutoDarkBleed : Mix(DarkCell, dark, DarkBleedMix));
    }

    private static Color Mix(Color from, Color to, double amount) => Color.FromArgb(
        255,
        (byte)Math.Round(from.R + ((to.R - from.R) * amount)),
        (byte)Math.Round(from.G + ((to.G - from.G) * amount)),
        (byte)Math.Round(from.B + ((to.B - from.B) * amount)));

    private static Color Rgb(int rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
