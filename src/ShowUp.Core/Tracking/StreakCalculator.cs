namespace ShowUp.Core.Tracking;

/// <summary>Consecutive completed training days: the current run and the best one.</summary>
public readonly record struct Streaks(int Current, int Longest);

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
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(rules);

        int run = 0;
        int longest = 0;
        HashSet<DateOnly> gracedWeeks = [];
        foreach (DayStatus day in days.Where(d => d.Date <= rules.Today && !d.CountsAsRest).OrderBy(d => d.Date))
        {
            if (day.Progress == DayProgress.Complete)
            {
                run++;
                longest = Math.Max(longest, run);
            }
            else if (rules.IsOpen(day.Date) || (rules.HasGrace(day.Date) && gracedWeeks.Add(rules.WeekOf(day.Date))))
            {
                continue;
            }
            else
            {
                run = 0;
            }
        }

        return new(run, longest);
    }
}
