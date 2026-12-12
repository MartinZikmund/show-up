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
/// keeps the strike. A lenient week's first such miss is graced. Backfilled crosses count as on time. Days while the program
/// was read-only don't count; strikes from before such a pause are carried. Nothing else is stored: it is worked out from the
/// crosses, their times and the rules every time.
/// </summary>
public static class StrikeCalculator
{
    public const int Limit = 3;

    public static StrikeTally Of(IReadOnlyList<DayStatus> days, IReadOnlyList<CompletedSession> completions, TrackingRules rules)
    {
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(completions);
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.Strikes is not { } state)
        {
            return StrikeTally.None;
        }

        var byDay = completions.ToLookup(c => c.DayIndex);
        var carried = state.CarriedDays.ToHashSet();
        List<DayStatus> strikes = [];
        HashSet<DateOnly> gracedWeeks = [];

        // Days outside the counting window (before it was on, or while read-only) count for nothing, not even the grace.
        foreach (var day in days.Where(d => !d.CountsAsRest && rules.IsStrikeClosed(d.Date)).OrderBy(d => d.Date))
        {
            if (carried.Contains(day.DayIndex))
            {
                // A carried lenient strike means that week's grace went to an earlier miss.
                gracedWeeks.Add(rules.WeekOf(day.Date));
                strikes.Add(day);
            }
            else if (day.Date >= state.Since && (state.PausedOn is not { } paused || day.Date < paused)
                && !DoneInTime(day, byDay[day.DayIndex])
                && !(rules.HasGrace(day.Date) && gracedWeeks.Add(rules.WeekOf(day.Date))))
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

    /// <summary>Every required session crossed by the day's cut-off, on the crossing device's clock (zone-independent).</summary>
    public static bool DoneInTime(DayStatus day, IEnumerable<CompletedSession> completions) =>
        day.RequiredCount > 0
        && completions
            .Where(c => c.SessionIndex >= 0 && c.SessionIndex < day.SessionCount && !day.OptionalSessions.Contains(c.SessionIndex))
            .Where(c => TrackingRules.CrossedInTime(day.Date, c))
            .Select(c => c.SessionIndex)
            .Distinct()
            .Count() >= day.RequiredCount;
}
