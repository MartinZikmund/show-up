using ShowUp.Core.Tracking;

namespace ShowUp.Core.Achievements;

/// <summary>
/// Works out which badges a history has earned, and on which day, from nothing but crosses and bonus workouts.
/// Nothing is stored: uncross something and the badge goes with it.
/// </summary>
public static class AchievementCalculator
{
    private static readonly (AchievementId Id, int Days)[] _streaks =
    [
        (AchievementId.Streak7, 7),
        (AchievementId.Streak30, 30),
        (AchievementId.Streak100, 100),
    ];

    private static readonly (AchievementId Id, int Count)[] _workoutTotals =
    [
        (AchievementId.Workouts10, 10),
        (AchievementId.Workouts50, 50),
        (AchievementId.Workouts100, 100),
        (AchievementId.Workouts500, 500),
    ];

    /// <summary>Every achievement in grid order; locked ones have no date.</summary>
    public static IReadOnlyList<AchievementState> Calculate(AchievementInput input)
    {
        var earned = EarnedDates(input);
        return [.. AchievementCatalog.All.Select(a => new AchievementState(a, earned.TryGetValue(a.Id, out var date) ? date : null))];
    }

    /// <summary>The badges earned in <paramref name="after"/> but not in <paramref name="before"/>, in grid order.</summary>
    public static IReadOnlyList<AchievementDefinition> NewlyEarned(AchievementInput before, AchievementInput after)
    {
        var had = EarnedDates(before).Keys.ToHashSet();
        return [.. EarnedDates(after).Keys.Where(id => !had.Contains(id)).Order().Select(AchievementCatalog.Get)];
    }

    private static Dictionary<AchievementId, DateOnly> EarnedDates(AchievementInput input)
    {
        Dictionary<AchievementId, DateOnly> earned = [];

        void Earn(AchievementId id, DateOnly? on)
        {
            if (on is { } date && (!earned.TryGetValue(id, out var known) || date < known))
            {
                earned[id] = date;
            }
        }

        foreach (var enrollment in input.Enrollments)
        {
            // Backfilled days were done before the app: they are history, not a streak or a first.
            var live = enrollment.Completions.Where(c => !c.Backfilled).ToList();
            Earn(AchievementId.FirstCross, live.Count == 0 ? null : live.Min(c => c.CompletedOn));

            var dates = Dates(enrollment.Completions);
            Earn(AchievementId.FirstWeek, Monotone(dates, d => enrollment.Weeks.Any(w => IsComplete(enrollment, d, w))));
            Earn(AchievementId.FirstPhase, Monotone(dates, d => enrollment.Phases.Any(p => IsComplete(enrollment, d, p))));
            Earn(AchievementId.FirstProgram, Monotone(dates, d => IsComplete(enrollment, d, new(0, enrollment.Shape.Count))));
            Earn(AchievementId.PerfectPhase, First(dates, d => enrollment.Phases.Any(p => IsComplete(enrollment, d, p) && OnTime(enrollment, d, p))));

            var liveDates = Dates(live);
            foreach (var (id, days) in _streaks)
            {
                Earn(id, Monotone(liveDates, d => StreakCalculator.Longest(Statuses(enrollment, live, d), RulesAt(enrollment, d, input.FirstDayOfWeek)) >= days));
            }
        }

        var workoutDates = input.Enrollments.SelectMany(e => e.Completions.Select(c => c.CompletedOn)).Concat(input.BonusDates).Order().ToList();
        foreach (var (id, count) in _workoutTotals)
        {
            Earn(id, workoutDates.Count >= count ? workoutDates[count - 1] : null);
        }

        var bonusDates = input.BonusDates.Order().ToList();
        Earn(AchievementId.Bonus10, bonusDates.Count >= 10 ? bonusDates[9] : null);
        return earned;
    }

    // The rules as they stood at the end of `on`, so no day is still "open" and a streak is judged like it was then.
    private static TrackingRules RulesAt(AchievementEnrollment enrollment, DateOnly on, DayOfWeek firstDayOfWeek) =>
        new(enrollment.Modes ?? new ModeTimeline(TrackingMode.Lenient, []), on.ToDateTime(new TimeOnly(23, 59)), firstDayOfWeek);

    private static List<DateOnly> Dates(IEnumerable<CompletedSession> completions) =>
        [.. completions.Select(c => c.CompletedOn).Distinct().Order()];

    // The days as they stood at the end of `on`: only crosses made by then count.
    private static List<DayStatus> Statuses(AchievementEnrollment enrollment, IEnumerable<CompletedSession> completions, DateOnly on)
    {
        var bySession = completions.Where(c => c.CompletedOn <= on).ToLookup(c => c.DayIndex, c => c.SessionIndex);
        return [.. enrollment.Shape.Select(day => day with { CompletedSessions = bySession[day.DayIndex].ToHashSet() })];
    }

    private static bool IsComplete(AchievementEnrollment enrollment, DateOnly on, DaySpan span) =>
        MilestoneDetector.IsProgramComplete([.. Statuses(enrollment, enrollment.Completions, on).Skip(span.Start).Take(span.End - span.Start)]);

    // No training day of the span was crossed after its date.
    private static bool OnTime(AchievementEnrollment enrollment, DateOnly on, DaySpan span)
    {
        var statuses = Statuses(enrollment, enrollment.Completions, on);
        for (int i = span.Start; i < span.End; i++)
        {
            var day = statuses[i];
            if (day.CountsAsRest)
            {
                continue;
            }

            if (enrollment.Completions.Any(c => c.DayIndex == i && c.CompletedOn <= on && !day.OptionalSessions.Contains(c.SessionIndex) && c.CompletedOn > day.Date))
            {
                return false;
            }
        }

        return true;
    }

    // More crosses never un-meet it, so the first day it holds can be found by halving.
    private static DateOnly? Monotone(List<DateOnly> dates, Func<DateOnly, bool> met)
    {
        if (dates.Count == 0 || !met(dates[^1]))
        {
            return null;
        }

        int low = 0;
        int high = dates.Count - 1;
        while (low < high)
        {
            int mid = (low + high) / 2;
            if (met(dates[mid]))
            {
                high = mid;
            }
            else
            {
                low = mid + 1;
            }
        }

        return dates[low];
    }

    private static DateOnly? First(List<DateOnly> dates, Func<DateOnly, bool> met) =>
        dates.Cast<DateOnly?>().FirstOrDefault(d => met(d!.Value));
}
