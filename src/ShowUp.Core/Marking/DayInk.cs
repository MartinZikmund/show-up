using Microsoft.UI;
using ShowUp.Core.Catalog;
using Windows.UI;

namespace ShowUp.Core.Marking;

/// <summary>A crossed day's colours. Null <paramref name="Fill"/> and <paramref name="Text"/> keep the normal card.</summary>
public readonly record struct DayInk(Color? Fill, Color Ink, Color? Text)
{
    /// <summary>On a break the colour drains out, whichever it was; the crosses stay.</summary>
    public static DayInk Paused(bool isDark) => isDark
        ? new(Color.FromArgb(255, 0x4D, 0x4D, 0x4D), Color.FromArgb(255, 0xE0, 0xE0, 0xE0), Color.FromArgb(255, 0xE0, 0xE0, 0xE0))
        : new(Color.FromArgb(255, 0x6B, 0x6B, 0x6B), Colors.White, Colors.White);

    /// <summary>Auto paints the day in the program's colour; a colour the user picked stays that colour, on the card.</summary>
    public static DayInk For(MarkerColor marker, string? accent, bool isDark)
    {
        if (marker == MarkerColor.Auto)
        {
            var palette = ProgramPalette.For(accent);
            return new(palette.Base, palette.Text, palette.Text);
        }

        var (light, dark) = MarkerPalette.Resolve(marker);
        return new(null, isDark ? dark : light, null);
    }
}
