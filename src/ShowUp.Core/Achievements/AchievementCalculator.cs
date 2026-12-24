using ShowUp.Core.Tracking;

namespace ShowUp.Core.Achievements;

/// <summary>
/// Works out which badges a history has earned, and on which day, from nothing but crosses and bonus workouts.
/// Nothing is stored: uncross something and the badge goes with it. Linear in the number of crosses and days
/// (streaks add a binary search), because it runs before every cross moment.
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
    public static IReadOnlyList<AchievementDefinition> NewlyEarned(AchievementInput before, AchievementInput after) =>
        NewlyEarned(EarnedIds(before), after);

    /// <summary>For callers that keep the earned set of the history between crosses.</summary>
    public static IReadOnlyList<AchievementDefinition> NewlyEarned(IReadOnlySet<AchievementId> had, AchievementInput after) =>
        [.. EarnedDates(after).Keys.Where(id => !had.Contains(id)).Order().Select(AchievementCatalog.Get)];

    public static IReadOnlySet<AchievementId> EarnedIds(AchievementInput input) => EarnedDates(input).Keys.ToHashSet();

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

            var crossed = enrollment.Completions
                .Where(c => c.DayIndex >= 0 && c.DayIndex < enrollment.Shape.Count)
                .GroupBy(c => (c.DayIndex, c.SessionIndex))
                .ToDictionary(g => g.Key, g => g.OrderBy(c => c.CompletedOn).First());

            Earn(AchievementId.FirstWeek, EarliestSpan(enrollment, enrollment.Weeks, crossed, liveOnTime: false, input));
            Earn(AchievementId.FirstPhase, EarliestSpan(enrollment, enrollment.Phases, crossed, liveOnTime: false, input));
            if (!enrollment.Failed)
            {
                Earn(AchievementId.FirstProgram, EarliestSpan(enrollment, [new(0, enrollment.Shape.Count)], crossed, liveOnTime: false, input));
            }

            Earn(AchievementId.PerfectPhase, EarliestSpan(enrollment, enrollment.Phases, crossed, liveOnTime: true, input));
            EarnStreaks(input, enrollment, live, Earn);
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

    private static void EarnStreaks(AchievementInput input, AchievementEnrollment enrollment, List<CompletedSession> live, Action<AchievementId, DateOnly?> earn)
    {
        var dates = live.Select(c => c.CompletedOn).Distinct().Order().ToList();
        if (dates.Count == 0)
        {
            return;
        }

        // The best the history ever reached is the most the last day shows; only thresholds under it can be dated.
        int best = StreakCalculator.Longest(Statuses(enrollment, live, dates[^1]), RulesAt(enrollment, dates[^1], enrollment.WeekStart ?? input.FirstDayOfWeek));
        foreach (var (id, days) in _streaks.Where(s => s.Days <= best))
        {
            // More crosses never shorten the best run, so the first day it holds can be found by halving.
            int low = 0;
            int high = dates.Count - 1;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (StreakCalculator.Longest(Statuses(enrollment, live, dates[mid]), RulesAt(enrollment, dates[mid], enrollment.WeekStart ?? input.FirstDayOfWeek)) >= days)
                {
                    high = mid;
                }
                else
                {
                    low = mid + 1;
                }
            }

            earn(id, dates[low]);
        }
    }

    // The day a span was finished: its last required session crossed. With liveOnTime, only a span where every
    // required session was crossed live and in time counts ("never missed").
    private static DateOnly? EarliestSpan(
        AchievementEnrollment enrollment,
        IReadOnlyList<DaySpan> spans,
        Dictionary<(int Day, int Session), CompletedSession> crossed,
        bool liveOnTime,
        AchievementInput input)
    {
        DateOnly? first = null;
        foreach (var span in spans)
        {
            if (SpanFinished(enrollment, span, crossed, liveOnTime, input) is { } date && (first is null || date < first))
            {
                first = date;
            }
        }

        return first;
    }

    private static DateOnly? SpanFinished(
        AchievementEnrollment enrollment,
        DaySpan span,
        Dictionary<(int Day, int Session), CompletedSession> crossed,
        bool liveOnTime,
        AchievementInput input)
    {
        DateOnly? finished = null;
        for (int i = span.Start; i < span.End && i < enrollment.Shape.Count; i++)
        {
            var day = enrollment.Shape[i];
            if (day.CountsAsRest)
            {
                continue;
            }

            for (int session = 0; session < day.SessionCount; session++)
            {
                if (day.OptionalSessions.Contains(session))
                {
                    continue;
                }

                if (!crossed.TryGetValue((i, session), out var cross) || (liveOnTime && (cross.Backfilled || !OnTime(enrollment, day, cross, input))))
                {
                    return null;
                }

                if (finished is null || cross.CompletedOn > finished)
                {
                    finished = cross.CompletedOn;
                }
            }
        }

        return finished;
    }

    // A lenient day is on time on its own date or before; a strict one until it closes (yesterday before noon).
    private static bool OnTime(AchievementEnrollment enrollment, DayStatus day, CompletedSession cross, AchievementInput input)
    {
        if (cross.CompletedOn <= day.Date)
        {
            return true;
        }

        var modes = enrollment.Modes ?? new ModeTimeline(TrackingMode.Lenient, []);
        if (modes.On(day.Date) != TrackingMode.Strict)
        {
            return false;
        }

        // Without a time the cut-off can't be judged, so the cross isn't proven in time.
        if (cross.CompletedAt == default)
        {
            return false;
        }

        var clock = TimeOnly.FromTimeSpan(TimeZoneInfo.ConvertTime(cross.CompletedAt, input.TimeZone ?? TimeZoneInfo.Utc).TimeOfDay);
        return new TrackingRules(modes, cross.CompletedOn.ToDateTime(clock), enrollment.WeekStart ?? input.FirstDayOfWeek).CanCross(day.Date);
    }

    // The rules as they stood at the end of `on`, so no day is still "open" and a streak is judged like it was then.
    private static TrackingRules RulesAt(AchievementEnrollment enrollment, DateOnly on, DayOfWeek firstDayOfWeek) =>
        new(enrollment.Modes ?? new ModeTimeline(TrackingMode.Lenient, []), on.ToDateTime(new TimeOnly(23, 59)), firstDayOfWeek);

    // The days as they stood at the end of `on`: only crosses made by then count.
    private static List<DayStatus> Statuses(AchievementEnrollment enrollment, IEnumerable<CompletedSession> completions, DateOnly on)
    {
        var bySession = completions.Where(c => c.CompletedOn <= on).ToLookup(c => c.DayIndex, c => c.SessionIndex);
        return [.. enrollment.Shape.Select(day => day with { CompletedSessions = bySession[day.DayIndex].ToHashSet() })];
    }
}
