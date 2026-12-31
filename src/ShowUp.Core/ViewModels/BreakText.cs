using ShowUp.Core.Localization;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.ViewModels;

/// <summary>How a break reads on the pages.</summary>
internal static class BreakText
{
    /// <summary>"Since 12/29. ..." or "Until 1/5. ...", for the days off themselves.</summary>
    public static string Waiting(ScheduleBreak? pause, IStringLocalizer localizer) => pause switch
    {
        null => "",
        { Until: { } until } => localizer["BreakWaitingUntilFormat", until.ToShortDayMonth()].Value,
        _ => localizer["BreakWaitingSinceFormat", pause.From.ToShortDayMonth()].Value,
    };

    /// <summary>"Break 12/29 – 1/2, 5 days" in the calendar; without an end while it's open.</summary>
    public static string Of(ScheduleBreak pause, DateOnly today, IStringLocalizer localizer)
    {
        var from = pause.From.ToShortDayMonth();
        var days = localizer.Format("BreakLength", pause.DaysOn(today));
        return pause.Until is { } until && until != pause.From
            ? localizer["BreakRangeFormat", from, until.ToShortDayMonth(), days].Value
            : localizer[pause.Until is null ? "BreakOpenFormat" : "BreakOneDayFormat", from, days].Value;
    }
}
