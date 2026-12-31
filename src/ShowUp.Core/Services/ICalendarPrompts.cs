using ShowUp.Core.Tracking;

namespace ShowUp.Core.Services;

/// <summary>Strict or lenient, and whether three strikes is on.</summary>
public readonly record struct TrackingChoice(TrackingMode Mode, bool Strikes);

/// <summary>Push the rest of the schedule back by <paramref name="Days"/> (1-30), or take the latest shift back.</summary>
public readonly record struct ShiftAnswer(int Days = 0, bool RemoveLatest = false);

/// <summary>A break from <paramref name="From"/>; <paramref name="Until"/> is the last day off, null when it isn't known yet.</summary>
public sealed record BreakAnswer(DateOnly From, DateOnly? Until);

/// <summary>The calendar's small input dialogs.</summary>
public interface ICalendarPrompts
{
    /// <summary>How to shift the schedule; null when cancelled.</summary>
    /// <param name="earlier">The program's shifts so far, oldest first.</param>
    Task<ShiftAnswer?> AskShiftAsync(IReadOnlyList<ScheduleShift> earlier, bool canRemoveLatest);

    /// <summary>Why and how long; null when cancelled.</summary>
    Task<BreakAnswer?> AskBreakAsync(BreakOffer offer);

    /// <summary>The mode from today on and three strikes, starting at <paramref name="current"/>; null when cancelled.</summary>
    /// <param name="canTurnOffStrikes">False once there's a strike: three strikes then stays on.</param>
    Task<TrackingChoice?> AskTrackingAsync(TrackingChoice current, bool canTurnOffStrikes);
}
