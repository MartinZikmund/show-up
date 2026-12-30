using ShowUp.Core.Catalog;
using Windows.UI;

namespace ShowUp.Core.Marking;

/// <summary>A crossed day's colours. Null <paramref name="Fill"/> and <paramref name="Text"/> keep the normal card.</summary>
public readonly record struct DayInk(Color? Fill, Color Ink, Color? Text)
{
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
