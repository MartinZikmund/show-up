namespace ShowUp.Core.ViewModels;

public static class PhaseNaming
{
    // Some programs name each phase after its only week; the same words twice is noise.
    // The catalog writes "Week 1" in English whatever the UI language, so both spellings count.
    public static bool RepeatsWeekLabel(string phaseName, string weekLabel, int weekNumber) =>
        string.Equals(phaseName, weekLabel, StringComparison.CurrentCultureIgnoreCase)
        || string.Equals(phaseName, FormattableString.Invariant($"Week {weekNumber}"), StringComparison.OrdinalIgnoreCase);
}
