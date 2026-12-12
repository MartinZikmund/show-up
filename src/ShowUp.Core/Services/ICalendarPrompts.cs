using ShowUp.Core.Tracking;

namespace ShowUp.Core.Services;

/// <summary>The calendar's small input dialogs.</summary>
public interface ICalendarPrompts
{
    /// <summary>Days (1-30) to push the rest of the schedule back, or null when cancelled.</summary>
    Task<int?> AskShiftDaysAsync();

    /// <summary>Strict or lenient from today on, starting at <paramref name="current"/>; null when cancelled.</summary>
    Task<TrackingMode?> AskTrackingModeAsync(TrackingMode current);
}
