using ShowUp.Core.Tracking;

namespace ShowUp.Core.Services;

/// <summary>Strict or lenient, and whether three strikes is on.</summary>
public readonly record struct TrackingChoice(TrackingMode Mode, bool Strikes);

/// <summary>The calendar's small input dialogs.</summary>
public interface ICalendarPrompts
{
    /// <summary>Days (1-30) to push the rest of the schedule back, or null when cancelled.</summary>
    Task<int?> AskShiftDaysAsync();

    /// <summary>The mode from today on and three strikes, starting at <paramref name="current"/>; null when cancelled.</summary>
    /// <param name="canTurnOffStrikes">False once there's a strike: three strikes then stays on.</param>
    Task<TrackingChoice?> AskTrackingAsync(TrackingChoice current, bool canTurnOffStrikes);
}
