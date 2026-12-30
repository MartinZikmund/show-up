namespace ShowUp.Core.Tracking;

/// <summary>What to ask before a crossed session is taken back.</summary>
public static class UncrossPrompt
{
    /// <summary>Says before it's gone: a new strike (the third ends the program), or a strict day past its cut-off that can't be crossed again.</summary>
    /// <returns>The message's resource key (day number, session, strikes) and the strikes there would be.</returns>
    public static (string Key, int Strikes) For(
        IReadOnlyList<DayStatus> statuses,
        IReadOnlyList<CompletedSession> completions,
        TrackingRules rules,
        int dayIndex,
        int session)
    {
        var before = StrikeCalculator.Of(statuses, completions, rules);
        var after = StrikeCalculator.AfterUncross(statuses, completions, rules, dayIndex, session);
        var key = after.Count > before.Count ? after.IsStruckOut ? "UncrossStrikeOutConfirmFormat" : "UncrossStrikeConfirmFormat"
            : rules.CanCross(statuses[dayIndex].Date) ? "UncrossConfirmFormat"
            : "UncrossFinalConfirmFormat";
        return (key, after.Count);
    }
}
