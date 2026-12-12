namespace ShowUp.Core.Tracking;

/// <summary>The days that count as strikes, oldest first (docs/three-strikes.md).</summary>
public sealed record StrikeTally(IReadOnlyList<DayStatus> Days)
{
    public static StrikeTally None { get; } = new([]);

    public int Count => Days.Count;

    public bool IsStruckOut => Count >= StrikeCalculator.Limit;

    /// <summary>What the counter shows: never more than the limit.</summary>
    public int Shown => Math.Min(Count, StrikeCalculator.Limit);

    /// <summary>The strike that ended the program, or null while it's still running.</summary>
    public DayStatus? Final => IsStruckOut ? Days[StrikeCalculator.Limit - 1] : null;

    /// <summary>1 for the first strike, 2 for the second, ...; 0 when the day isn't a strike.</summary>
    public int NumberOf(int dayIndex)
    {
        for (int i = 0; i < Days.Count; i++)
        {
            if (Days[i].DayIndex == dayIndex)
            {
                return i + 1;
            }
        }

        return 0;
    }
}

/// <summary>
/// Three strikes: a training day, on or after the day the option was turned on, that wasn't crossed off by noon the next
/// day (<see cref="TrackingRules.StrikeCloseOf"/>) is a strike for good, in either mode; crossing it later marks it done but
/// keeps the strike. A lenient week's first such miss is graced. Backfilled crosses count as on time. Nothing is stored:
/// it is worked out from the crosses, their times and the rules every time, so every device reaches the same count.
/// </summary>
public static class StrikeCalculator
{
    public const int Limit = 3;

    public static StrikeTally Of(IReadOnlyList<DayStatus> days, IReadOnlyList<CompletedSession> completions, TrackingRules rules)
    {
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(completions);
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.StrikesSince is not { } since)
        {
            return StrikeTally.None;
        }

        var byDay = completions.ToLookup(c => c.DayIndex);
        List<DayStatus> strikes = [];
        HashSet<DateOnly> gracedWeeks = [];

        // Grace spent by a miss before strikes were on stays spent, like the streak's.
        foreach (var day in days.Where(d => !d.CountsAsRest && rules.IsStrikeClosed(d.Date)).OrderBy(d => d.Date))
        {
            if (DoneInTime(day, byDay[day.DayIndex], rules)
                || (rules.HasGrace(day.Date) && gracedWeeks.Add(rules.WeekOf(day.Date))))
            {
                continue;
            }

            if (day.Date >= since)
            {
                strikes.Add(day);
            }
        }

        return new(strikes);
    }

    /// <summary>The strikes once one crossed session is taken back, for the uncross confirmation.</summary>
    public static StrikeTally AfterUncross(
        IReadOnlyList<DayStatus> days, IReadOnlyList<CompletedSession> completions, TrackingRules rules, int dayIndex, int sessionIndex)
    {
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(completions);
        List<DayStatus> after = [.. days];
        int at = after.FindIndex(d => d.DayIndex == dayIndex);
        if (at >= 0)
        {
            after[at] = after[at] with { CompletedSessions = after[at].CompletedSessions.Where(s => s != sessionIndex).ToHashSet() };
        }

        return Of(after, [.. completions.Where(c => c.DayIndex != dayIndex || c.SessionIndex != sessionIndex)], rules);
    }

    // Every required session crossed by the cut-off. A backfilled cross was done before the app, on its day.
    private static bool DoneInTime(DayStatus day, IEnumerable<CompletedSession> completions, TrackingRules rules) =>
        day.RequiredCount > 0
        && completions
            .Where(c => c.SessionIndex >= 0 && c.SessionIndex < day.SessionCount && !day.OptionalSessions.Contains(c.SessionIndex))
            .Where(c => c.Backfilled || rules.CrossedInTime(day.Date, c.CompletedAt))
            .Select(c => c.SessionIndex)
            .Distinct()
            .Count() >= day.RequiredCount;
}
