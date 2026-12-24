namespace ShowUp.Core.Tracking;

/// <summary>Consecutive completed training days: the current run and the best one.</summary>
public readonly record struct Streaks(int Current, int Longest);

/// <summary>How a training day up to today stands for the streak (and for three strikes).</summary>
public enum DayOutcome
{
    Done,

    /// <summary>Today, or a strict yesterday before noon: it can still be crossed.</summary>
    Open,

    /// <summary>A lenient week's one forgiven miss.</summary>
    Graced,

    /// <summary>Missed for good: it breaks the streak, and with three strikes on it is a strike.</summary>
    Missed,
}

/// <summary>
/// The one place streaks are computed (Calendar, Today, the cross moment, History, Statistics). Rest days are skipped,
/// an open day (<see cref="TrackingRules.IsOpen"/>) doesn't break the run, a lenient week forgives one missed training
/// day, and any other miss breaks it. A graced day keeps the run alive but doesn't count. Backfilled crosses count
/// like any other.
/// </summary>
public static class StreakCalculator
{
    public static int Current(IReadOnlyList<DayStatus> days, TrackingRules rules) => Of(days, rules).Current;

    public static int Longest(IReadOnlyList<DayStatus> days, TrackingRules rules) => Of(days, rules).Longest;

    public static Streaks Of(IReadOnlyList<DayStatus> days, TrackingRules rules)
    {
        int run = 0;
        int longest = 0;
        foreach (var (_, outcome) in Walk(days, rules))
        {
            if (outcome == DayOutcome.Done)
            {
                run++;
                longest = Math.Max(longest, run);
            }
            else if (outcome == DayOutcome.Missed)
            {
                run = 0;
            }
        }

        return new(run, longest);
    }

    /// <summary>Training days up to today in date order, each with its outcome. Grace goes to a week's first miss.</summary>
    public static IEnumerable<(DayStatus Day, DayOutcome Outcome)> Walk(IReadOnlyList<DayStatus> days, TrackingRules rules)
    {
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(rules);
        return WalkIterator(days, rules);
    }

    private static IEnumerable<(DayStatus Day, DayOutcome Outcome)> WalkIterator(IReadOnlyList<DayStatus> days, TrackingRules rules)
    {
        HashSet<DateOnly> gracedWeeks = [];
        foreach (DayStatus day in days.Where(d => d.Date <= rules.Today && !d.CountsAsRest).OrderBy(d => d.Date))
        {
            yield return (day, day.Progress == DayProgress.Complete ? DayOutcome.Done
                : rules.IsOpen(day.Date) ? DayOutcome.Open
                : rules.HasGrace(day.Date) && gracedWeeks.Add(rules.WeekOf(day.Date)) ? DayOutcome.Graced
                : DayOutcome.Missed);
        }
    }
}
