using CommunityToolkit.Mvvm.Input;

namespace ShowUp.Core.ViewModels;

/// <summary>A program week: one calendar row of up to seven days.</summary>
public sealed partial class CalendarWeekViewModel(string phaseName, int weekNumber, bool isPhaseStart, string weekLabel, string openLabel, IRelayCommand<CalendarWeekViewModel>? openCommand, IReadOnlyList<CalendarDayViewModel> days) : ObservableObject
{
    public string PhaseName { get; } = phaseName;

    public int WeekNumber { get; } = weekNumber;

    /// <summary>The first week of its phase, which carries the phase header, unless the phase is named exactly like the week.</summary>
    public bool IsPhaseStart { get; } = isPhaseStart;

    public string WeekLabel { get; } = weekLabel;

    /// <summary>"Open week 3", for the button beside the row.</summary>
    public string OpenLabel { get; } = openLabel;

    public IRelayCommand<CalendarWeekViewModel>? OpenCommand { get; } = openCommand;

    public IReadOnlyList<CalendarDayViewModel> Days { get; } = days;

    /// <summary>The days with something to do, one dot each in the week strip.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CalendarDayViewModel> TrainingDays { get; internal set; } = [];

    /// <summary>"2 of 5 done"; empty for a week of rest.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutomationName))]
    public partial string DoneText { get; internal set; } = "";

    /// <summary>The same for the whole phase; only the week that carries its header has it.</summary>
    [ObservableProperty]
    public partial string PhaseDoneText { get; internal set; } = "";

    /// <summary>"Mon", "Today", "Wed": right for this week even after a shift.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> WeekdayLabels { get; internal set; } = [];

    /// <summary>"Break 12/29 – 1/2, 5 days", in the week the program went on in; empty without one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutomationName), nameof(HasBreak))]
    public partial string BreakText { get; internal set; } = "";

    public bool HasBreak => BreakText.Length > 0;

    /// <summary>The Week view shows this one.</summary>
    [ObservableProperty]
    public partial bool IsShown { get; internal set; }

    /// <summary>Today is in this week.</summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; internal set; }

    public string AutomationName => DoneText.Length > 0 ? $"{WeekLabel}, {DoneText}" : WeekLabel;
}
