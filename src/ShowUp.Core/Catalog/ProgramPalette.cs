using System.Globalization;
using Microsoft.UI;
using ShowUp.Core.Marking;
using Windows.UI;

namespace ShowUp.Core.Catalog;

/// <summary>
/// A program cover's colours from its accent: the accent, a glow for one corner, and black or white text.
/// The glow moves away from the text colour, so text is never harder to read than on the plain accent.
/// </summary>
public sealed record ProgramPalette(Color Base, Color Glow, Color Text)
{
    private const double MinTextContrast = 4.5;
    private const double YellowHue = 60;
    private const double BlueHue = 240;

    private static readonly Color _fallback = Color.FromArgb(255, 0x44, 0x4B, 0x52);

    public bool HasWhiteText => Text == Colors.White;

    public static ProgramPalette For(string? accent)
    {
        var color = Parse(accent);
        var (hue, saturation, lightness) = ToHsl(color);

        // Light leans towards yellow and shadow towards blue, which keeps the glow from looking muddy.
        return ColorContrast.Ratio(Colors.White, color) >= MinTextContrast
            ? new(color, FromHsl(Towards(hue, BlueHue, 14), saturation, lightness * 0.62), Colors.White)
            : new(color, FromHsl(Towards(hue, YellowHue, 18), saturation, lightness + ((1 - lightness) * 0.45)), Colors.Black);
    }

    /// <summary>"#RRGGBB"; anything else is slate.</summary>
    public static Color Parse(string? hex) =>
        hex?.TrimStart('#') is { Length: 6 } digits && uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb)
            ? Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
            : _fallback;

    private static double Towards(double hue, double target, double maxStep)
    {
        double distance = ((target - hue + 540) % 360) - 180;
        return (hue + Math.Clamp(distance, -maxStep, maxStep) + 360) % 360;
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
