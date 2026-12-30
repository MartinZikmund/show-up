using ShowUp.Core.Catalog;

namespace ShowUp.Core.ViewModels;

/// <summary>One session of today's schedule, with the button that crosses it off.</summary>
public sealed partial class TodaySessionViewModel : ObservableObject
{
    public TodaySessionViewModel(
        int index,
        string name,
        int? durationMinutes,
        WorkoutKind kind,
        string kindLabel,
        string durationLabel,
        string crossAutomationName,
        bool isOptional,
        bool isDone,
        Func<TodaySessionViewModel, Task> cross)
    {
        Index = index;
        Name = name;
        DurationMinutes = durationMinutes;
        Kind = kind;
        KindLabel = kindLabel;
        DurationLabel = durationLabel;
        CrossAutomationName = crossAutomationName;
        IsOptional = isOptional;
        IsDone = isDone;
        CrossCommand = new AsyncRelayCommand(() => cross(this));
    }

    public int Index { get; }

    public string Name { get; }

    public string WorkoutId { get; init; } = "";

    public int? DurationMinutes { get; }

    public WorkoutKind Kind { get; }

    public string KindLabel { get; }

    /// <summary>"30 min", or empty when the workout has no set length.</summary>
    public string DurationLabel { get; }

    /// <summary>"Cross off Upper Body Power 1": every card's button needs its own accessible name.</summary>
    public string CrossAutomationName { get; }

    public bool IsOptional { get; }

    /// <summary>This workout on the publisher's streaming service, when the catalog has it.</summary>
    public Uri? StreamUri { get; init; }

    public bool HasStream => StreamUri is not null;

    public IAsyncRelayCommand? WatchCommand { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen))]
    public partial bool IsDone { get; set; }

    public bool IsOpen => !IsDone;

    /// <summary>The day's marks sit on the latest crossed session's card only.</summary>
    [ObservableProperty]
    public partial bool ShowsMarks { get; set; }

    /// <summary>The program card this session sits in; its marks are drawn on <see cref="ShowsMarks"/> cards.</summary>
    public TodayProgramViewModel? Program { get; internal set; }

    /// <summary>The program is read-only (Pro lapsed), so the cross button is disabled.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCross))]
    public partial bool IsReadOnly { get; set; }

    public bool CanCross => !IsReadOnly;

    public IAsyncRelayCommand CrossCommand { get; }
}
