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
/// Three strikes: a training day missed for good, on or after the day the option was turned on, is a strike, and the
/// third one fails the program. A strike is exactly a day that breaks the streak (<see cref="StreakCalculator.Walk"/>):
/// strict once the day closes, lenient once the week's grace day is spent. Nothing is stored; it is worked out from the
/// crosses and the rules every time, so every device reaches the same count.
/// </summary>
public static class StrikeCalculator
{
    public const int Limit = 3;

    public static StrikeTally Of(IReadOnlyList<DayStatus> days, TrackingRules rules)
    {
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.StrikesSince is not { } since)
        {
            return StrikeTally.None;
        }

        return new([.. StreakCalculator.Walk(days, rules).Where(d => d.Outcome == DayOutcome.Missed && d.Day.Date >= since).Select(d => d.Day)]);
    }

    /// <summary>The strikes once one crossed session is taken back, for the uncross confirmation.</summary>
    public static StrikeTally AfterUncross(IReadOnlyList<DayStatus> days, TrackingRules rules, int dayIndex, int sessionIndex)
    {
        ArgumentNullException.ThrowIfNull(days);
        List<DayStatus> after = [.. days];
        int at = after.FindIndex(d => d.DayIndex == dayIndex);
        if (at >= 0)
        {
            after[at] = after[at] with { CompletedSessions = after[at].CompletedSessions.Where(s => s != sessionIndex).ToHashSet() };
        }

        return Of(after, rules);
    }
}
