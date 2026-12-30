using ShowUp.Core.Catalog;

namespace ShowUp.Core.ViewModels;

/// <summary>One program in the browse grid. The facts are those of its longest track.</summary>
/// <param name="Publisher">Who makes the program; "My schedule" for the user's own.</param>
/// <param name="AverageText">"48 min", or that the length varies.</param>
/// <param name="IntensityLevel">1 to 4, 0 when unknown.</param>
public sealed partial record ProgramCardViewModel(
    string Id,
    string Name,
    string Family,
    string Publisher,
    int TotalDays,
    int TrackCount,
    string AccentColor,
    IReadOnlyList<ProgramDayKind> DayKinds,
    VerificationLevel Verification,
    string DaysText,
    string AverageText,
    int IntensityLevel,
    string IntensityText,
    string SummaryText,
    string VerificationText,
    string VerificationTooltip,
    string AutomationName)
{
    public bool IsCommunityVerified => Verification == VerificationLevel.Community;

    public bool HasIntensity => IntensityLevel > 0;

    public string AutomationId => $"ProgramCard_{Id}";

    public bool IsCustom => Verification == VerificationLevel.Custom;
}
