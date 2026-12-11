using ShowUp.Core.Tracking;

namespace ShowUp.Core.Achievements;

/// <summary>A half-open range of day indexes: a week or a phase.</summary>
public readonly record struct DaySpan(int Start, int End);

/// <summary>One enrollment as the calculator sees it.</summary>
/// <param name="Shape">Every day with its date and sessions; the completed sets are ignored, <paramref name="Completions"/> decide.</param>
/// <param name="Completions">Every counted cross (rest sessions left out), backfilled ones included.</param>
/// <param name="Phases">Empty for a one-phase program: it has no phase to finish, like the cross moment.</param>
/// <param name="Modes">Strict or lenient over time; lenient (grace days) when null.</param>
public sealed partial record AchievementEnrollment(
    Guid Id,
    IReadOnlyList<DayStatus> Shape,
    IReadOnlyList<CompletedSession> Completions,
    IReadOnlyList<DaySpan> Weeks,
    IReadOnlyList<DaySpan> Phases,
    ModeTimeline? Modes = null);

/// <param name="FirstDayOfWeek">Where a lenient grace week starts: the culture's first day.</param>
public sealed record AchievementInput(
    IReadOnlyList<AchievementEnrollment> Enrollments,
    IReadOnlyList<DateOnly> BonusDates,
    DayOfWeek FirstDayOfWeek = DayOfWeek.Monday)
{
    /// <summary>The same history with one more live cross, as if it had just been made.</summary>
    public AchievementInput WithCross(Guid enrollmentId, int dayIndex, int sessionIndex, DateOnly on) =>
        this with
        {
            Enrollments =
            [
                .. Enrollments.Select(e => e.Id != enrollmentId || e.Completions.Any(c => c.DayIndex == dayIndex && c.SessionIndex == sessionIndex)
                    ? e
                    : e with { Completions = [.. e.Completions, new CompletedSession(dayIndex, sessionIndex, Guid.NewGuid(), on)] }),
            ],
        };
}
