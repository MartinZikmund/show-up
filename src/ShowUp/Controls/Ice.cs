using Windows.UI;

namespace ShowUp.Controls;

/// <summary>The colours of a frozen calendar day. Cells are coloured from code, so these follow the cell's theme here, not in Colors.xaml.</summary>
internal static class Ice
{
    /// <summary>A crossed day's small mark in the week strip.</summary>
    public static Color Mark { get; } = Color.FromArgb(255, 0x47, 0x79, 0x97);

    public static Color Text(bool isDark, bool isCrossed) => (isDark, isCrossed) switch
    {
        (_, true) => Microsoft.UI.Colors.White,
        (true, false) => Color.FromArgb(255, 0xBB, 0xD7, 0xE6),
        _ => Color.FromArgb(255, 0x3B, 0x60, 0x76),
    };

    public static Color Border(bool isDark, bool isCrossed) => (isDark, isCrossed) switch
    {
        (false, true) => Color.FromArgb(255, 0x33, 0x5E, 0x78),
        (false, false) => Color.FromArgb(255, 0xA9, 0xCB, 0xDE),
        _ => Color.FromArgb(255, 0x41, 0x60, 0x6F),
    };

    /// <summary>Lighter at the top left, like light on ice. White text keeps 4.5:1 on a crossed day's lightest corner.</summary>
    public static Brush Sheet(bool isDark, bool isCrossed)
    {
        var (light, deep) = (isDark, isCrossed) switch
        {
            (false, false) => (Color.FromArgb(255, 0xF4, 0xFA, 0xFD), Color.FromArgb(255, 0xCF, 0xE4, 0xF0)),
            (false, true) => (Color.FromArgb(255, 0x47, 0x79, 0x97), Color.FromArgb(255, 0x33, 0x5E, 0x78)),
            (true, false) => (Color.FromArgb(255, 0x2A, 0x42, 0x4F), Color.FromArgb(255, 0x1C, 0x2E, 0x39)),
            _ => (Color.FromArgb(255, 0x3D, 0x6A, 0x84), Color.FromArgb(255, 0x2C, 0x50, 0x68)),
        };
        return new LinearGradientBrush
        {
            StartPoint = new(0, 0),
            EndPoint = new(1, 1),
            GradientStops = { new() { Color = light, Offset = 0 }, new() { Color = deep, Offset = 1 } },
        };
    }
}
