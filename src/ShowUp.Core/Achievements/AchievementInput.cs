using ShowUp.Core.Tracking;

namespace ShowUp.Core.Achievements;

/// <summary>A half-open range of day indexes: a week or a phase.</summary>
public readonly record struct DaySpan(int Start, int End);

/// <summary>One enrollment as the calculator sees it.</summary>
/// <param name="Shape">Every day with its date and sessions; the completed sets are ignored, <paramref name="Completions"/> decide.</param>
/// <param name="Completions">Every counted cross (see <see cref="Counts"/>), backfilled ones included.</param>
/// <param name="Phases">Empty for a one-phase program: it has no phase to finish, like the cross moment.</param>
/// <param name="Modes">Strict or lenient over time; lenient (grace days) when null.</param>
/// <param name="RestSessions">Sessions whose workout is rest: crossing one is not a workout.</param>
/// <param name="Failed">Struck out (docs/three-strikes.md): never a finished program, whatever its crosses say.</param>
/// <param name="WeekStart">The program's own week start for the lenient grace; the input's when null.</param>
public sealed partial record AchievementEnrollment(
    Guid Id,
    IReadOnlyList<DayStatus> Shape,
    IReadOnlyList<CompletedSession> Completions,
    IReadOnlyList<DaySpan> Weeks,
    IReadOnlyList<DaySpan> Phases,
    ModeTimeline? Modes = null,
    IReadOnlySet<(int Day, int Session)>? RestSessions = null,
    bool Failed = false,
    DayOfWeek? WeekStart = null)
{
    /// <summary>Whether a cross of this session counts at all: it exists in the schedule and isn't a rest session.</summary>
    public bool Counts(int dayIndex, int sessionIndex) =>
        dayIndex >= 0 && dayIndex < Shape.Count
        && sessionIndex >= 0 && sessionIndex < Shape[dayIndex].SessionCount
        && RestSessions?.Contains((dayIndex, sessionIndex)) != true;
}

/// <param name="FirstDayOfWeek">Where a lenient grace week starts: the culture's first day.</param>
/// <param name="TimeZone">Turns a cross's moment into the local clock time a strict day's cut-off is judged by; UTC when null.</param>
public sealed record AchievementInput(
    IReadOnlyList<AchievementEnrollment> Enrollments,
    IReadOnlyList<DateOnly> BonusDates,
    DayOfWeek FirstDayOfWeek = DayOfWeek.Monday,
    TimeZoneInfo? TimeZone = null)
{
    /// <summary>
    /// The same history with one more live cross, as if it had just been made. A session that doesn't count (rest, or not in
    /// the schedule) or is already crossed leaves it unchanged, so a preview can never differ from what the history will show.
    /// </summary>
    public AchievementInput WithCross(Guid enrollmentId, int dayIndex, int sessionIndex, DateOnly on, DateTimeOffset at = default) =>
        this with
        {
            Enrollments =
            [
                .. Enrollments.Select(e => e.Id != enrollmentId || !e.Counts(dayIndex, sessionIndex) || e.Completions.Any(c => c.DayIndex == dayIndex && c.SessionIndex == sessionIndex)
                    ? e
                    : e with { Completions = [.. e.Completions, new CompletedSession(dayIndex, sessionIndex, Guid.NewGuid(), on, CompletedAt: at)] }),
            ],
        };
}
