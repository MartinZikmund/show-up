using ShowUp.Core.Marking;

namespace ShowUp.Services.Marking;

/// <summary>
/// The pen thickness the marker controls draw with right now. <see cref="MarkerBrushUpdater"/> sets it from the synced
/// setting; every <c>InkView</c> and <c>MarkerCrossControl</c> listens to <see cref="Changed"/> and redraws.
/// </summary>
public static class PenThicknessScale
{
    public static double Current { get; private set; } = PenThickness.Medium.Scale();

    public static event EventHandler? Changed;

    public static void Set(PenThickness thickness)
    {
        var scale = thickness.Scale();
        if (scale == Current)
        {
            return;
        }

        Current = scale;
        Changed?.Invoke(null, EventArgs.Empty);
    }
}
