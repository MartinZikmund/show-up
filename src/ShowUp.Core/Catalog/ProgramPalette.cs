using System.Globalization;
using Microsoft.UI;
using ShowUp.Core.Marking;
using Windows.UI;

namespace ShowUp.Core.Catalog;

/// <summary>
/// A program's colours from its accent: the accent with black or white text on it, and a deeper one for white text.
/// </summary>
public sealed record ProgramPalette(Color Base, Color Text)
{
    private const double MinTextContrast = 4.5;

    private static readonly Color _fallback = Color.FromArgb(255, 0x44, 0x4B, 0x52);

    /// <summary>The accent, darkened only as far as white text needs. Tints photos and fills crossed days.</summary>
    public Color Deep { get; } = Deepen(Base);

    public static ProgramPalette For(string? accent)
    {
        var color = Parse(accent);
        return new(color, ColorContrast.Ratio(Colors.White, color) >= MinTextContrast ? Colors.White : Colors.Black);
    }

    /// <summary>"#RRGGBB"; anything else is slate.</summary>
    public static Color Parse(string? hex) =>
        hex?.TrimStart('#') is { Length: 6 } digits && uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb)
            ? Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
            : _fallback;

    private static Color Deepen(Color color)
    {
        var (hue, saturation, lightness) = ToHsl(color);
        while (ColorContrast.Ratio(Colors.White, color) < MinTextContrast)
        {
            lightness -= 0.01;
            color = FromHsl(hue, saturation, lightness);
        }

        return color;
    }

    private static (double Hue, double Saturation, double Lightness) ToHsl(Color color)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double range = max - min;
        double lightness = (max + min) / 2;
        if (range == 0)
        {
            return (0, 0, lightness);
        }

        double sector = max == r ? (((g - b) / range) + 6) % 6
            : max == g ? ((b - r) / range) + 2
            : ((r - g) / range) + 4;
        return (sector * 60, range / (1 - Math.Abs((2 * lightness) - 1)), lightness);
    }

    private static Color FromHsl(double hue, double saturation, double lightness)
    {
        double amplitude = saturation * Math.Min(lightness, 1 - lightness);
        return Color.FromArgb(255, Channel(0), Channel(8), Channel(4));

        byte Channel(int n)
        {
            double k = (n + (hue / 30)) % 12;
            return (byte)Math.Round(255 * (lightness - (amplitude * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)))));
        }
    }
}
