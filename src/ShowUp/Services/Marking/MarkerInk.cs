using ShowUp.Core.Marking;

namespace ShowUp.Services.Marking;

/// <summary>
/// The marker colour in use right now. <see cref="MarkerBrushUpdater"/> sets it; a calendar day needs to know
/// whether it is <see cref="MarkerColor.Auto"/>, which a brush can't tell.
/// </summary>
public static class MarkerInk
{
    public static MarkerColor Current { get; private set; } = MarkerColor.Auto;

    public static event EventHandler? Changed;

    public static void Set(MarkerColor color)
    {
        if (color == Current)
        {
            return;
        }

        Current = color;
        Changed?.Invoke(null, EventArgs.Empty);
    }
}
