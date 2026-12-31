using ShowUp.Core.Catalog;

namespace ShowUp.Core.ViewModels;

/// <summary>One program in the browse grid. The facts are those of its longest track.</summary>
/// <param name="Publisher">Who makes the program; "My schedule" for the user's own.</param>
/// <param name="AverageText">"48 min", or that the length varies.</param>
/// <param name="IntensityLevel">1 to 4, 0 when unknown.</param>
/// <param name="AverageMinutes">Null when the length varies too much to say.</param>
public sealed partial record ProgramCardViewModel(
    string Id,
    string Name,
    string Family,
    string Publisher,
    int TotalDays,
    int TrackCount,
    string AccentColor,
    string PhotoKey,
    VerificationLevel Verification,
    string DaysText,
    string AverageText,
    int IntensityLevel,
    string IntensityText,
    string SummaryText,
    string VerificationText,
    string VerificationTooltip,
    string AutomationName,
    ProgramType Type,
    int? AverageMinutes)
{
    public bool IsCommunityVerified => Verification == VerificationLevel.Community;

    public bool HasIntensity => IntensityLevel > 0;

    public string AutomationId => $"ProgramCard_{Id}";

    public bool IsCustom => Verification == VerificationLevel.Custom;
}
