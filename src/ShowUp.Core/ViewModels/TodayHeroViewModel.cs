using ShowUp.Core.Catalog;
using ShowUp.Core.Localization;
using ShowUp.Core.Marking;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.ViewModels;

public enum HeroState
{
    Ready,

    /// <summary>Some of today's required workouts are crossed.</summary>
    PartlyDone,

    /// <summary>All required ones are; optional ones may be left.</summary>
    Done,

    Rest,

    /// <summary>Nothing scheduled today: before the start, after the end, or a gap from a shift.</summary>
    OffSchedule,

    /// <summary>Sick or away (docs/breaks.md): the program waits.</summary>
    OnBreak,

    /// <summary>Pro lapsed and this isn't the primary program.</summary>
    ReadOnly,
}

/// <summary>Today's photo: the selected program's workout, its facts and what can be done with it. Its marks are the <see cref="Program"/>'s.</summary>
public sealed partial class TodayHeroViewModel : ObservableObject
{
    private TodaySessionViewModel? _next;
    private TodaySessionViewModel? _other;
    private (int Day, int Session)? _chosen;
    private Action? _updateAgain;
    private int? _resultSession;

    internal TodayHeroViewModel(TodayProgramViewModel program, Func<Task> undo, Func<Task> endBreak, Func<int, Task> logResults)
    {
        Program = program;
        CrossCommand = new AsyncRelayCommand(() => _next?.CrossCommand.ExecuteAsync(null) ?? Task.CompletedTask, () => _next is not null && !IsReadOnly);
        EndBreakCommand = new AsyncRelayCommand(endBreak);
        UndoCommand = new AsyncRelayCommand(undo, () => CanUndo);
        LogResultsCommand = new AsyncRelayCommand(() => _resultSession is { } session ? logResults(session) : Task.CompletedTask, () => CanLogResults);
        SwitchCommand = new RelayCommand(Switch, () => _other is not null && !IsReadOnly);
        WatchCommand = new AsyncRelayCommand(() => _next?.WatchCommand?.ExecuteAsync(null) ?? Task.CompletedTask, () => CanWatch);
    }

    /// <summary>Raised after every refresh, when all of the photo's facts and its program's marks are current.</summary>
    public event EventHandler? Updated;

    public TodayProgramViewModel Program { get; }

    public Guid EnrollmentId => Program.EnrollmentId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReadOnly), nameof(IsOnBreak))]
    public partial HeroState State { get; private set; }

    public bool IsReadOnly => State == HeroState.ReadOnly;

    public bool IsOnBreak => State == HeroState.OnBreak;

    /// <summary>The cross is being drawn on the photo right now.</summary>
    [ObservableProperty]
    public partial bool IsDrawing { get; set; }

    /// <summary>The workout to do next, what was done, "Rest day" or "Nothing scheduled today".</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    /// <summary>A sentence for days without a workout and for read-only programs.</summary>
    [ObservableProperty]
    public partial string MessageText { get; private set; } = "";

    /// <summary>"Day 38 of 56".</summary>
    [ObservableProperty]
    public partial string DayText { get; private set; } = "";

    [ObservableProperty]
    public partial string DurationText { get; private set; } = "";

    /// <summary>"Last time 10:30", what this workout gave before; empty when it was never logged.</summary>
    [ObservableProperty]
    public partial string LastTimeText { get; private set; } = "";

    /// <summary>"14 to go", workout days from today on; a missed day isn't one of them.</summary>
    [ObservableProperty]
    public partial string ToGoText { get; private set; } = "";

    /// <summary>"1 of 2", only on days with several workouts.</summary>
    [ObservableProperty]
    public partial string ProgressText { get; private set; } = "";

    /// <summary>Today's logged number.</summary>
    [ObservableProperty]
    public partial string ResultText { get; private set; } = "";

    /// <summary>"Cross off Abs", when only an optional workout is left.</summary>
    [ObservableProperty]
    public partial string OptionalText { get; private set; } = "";

    /// <summary>"Abs first", when more than one workout is open.</summary>
    [ObservableProperty]
    public partial string SwitchText { get; private set; } = "";

    [ObservableProperty]
    public partial int Streak { get; private set; }

    [ObservableProperty]
    public partial string PhotoKey { get; private set; } = "";

    [ObservableProperty]
    public partial string AccentColor { get; private set; } = "";

    [ObservableProperty]
    public partial bool CanUndo { get; private set; }

    [ObservableProperty]
    public partial bool CanLogResults { get; private set; }

    [ObservableProperty]
    public partial bool CanWatch { get; private set; }

    /// <summary>Crosses the workout on the photo off: required ones come first, unless the user switched.</summary>
    public IAsyncRelayCommand CrossCommand { get; }

    /// <summary>Takes the latest cross of today back, after asking.</summary>
    public IAsyncRelayCommand UndoCommand { get; }

    /// <summary>"I'm back": the program goes on today.</summary>
    public IAsyncRelayCommand EndBreakCommand { get; }

    public IAsyncRelayCommand LogResultsCommand { get; }

    public IAsyncRelayCommand WatchCommand { get; }

    /// <summary>Offers another open workout of the day instead: the order is up to the user.</summary>
    public IRelayCommand SwitchCommand { get; }

    /// <summary>False once the day or the workout on the photo is no longer the one being drawn: midnight, or a cross from elsewhere.</summary>
    public bool Offers(CrossMomentInfo info) =>
        info.EnrollmentId == EnrollmentId && info.DayNumber == Program.DayNumber && info.SessionIndex == _next?.Index;

    internal void Update(DueProgram due, IReadOnlyDictionary<string, Workout> workouts, IReadOnlyList<HeadlineResult> headlines, UnitSystem units, IStringLocalizer localizer)
    {
        _updateAgain = () => Update(due, workouts, headlines, units, localizer);
        var active = due.Active;
        var day = due.Day;
        var sessions = Program.Sessions;
        var open = sessions.Where(s => !s.IsDone).ToList();
        List<TodaySessionViewModel> order = [.. open.OrderBy(s => s.IsOptional)];
        _next = order.Find(s => _chosen == (Program.DayIndex, s.Index)) ?? order.FirstOrDefault();
        _other = _next is not null && order.Count > 1 ? order[(order.IndexOf(_next) + 1) % order.Count] : null;
        List<TodaySessionViewModel> done = [.. sessions.Where(s => s.IsDone)];

        State = StateOf(due);
        List<TodaySessionViewModel> named = State == HeroState.Done || _next is null ? done : [_next];
        (Title, MessageText) = State switch
        {
            HeroState.Rest => (localizer["TodayRestDayTitle"].Value, localizer["TodayRestDayMessage"].Value),
            HeroState.OffSchedule => (localizer["TodayOffScheduleTitle"].Value, localizer["TodayOffScheduleMessage"].Value),
            HeroState.OnBreak => (localizer["BreakTitle"].Value, BreakText.Waiting(active.Calendar.CurrentBreak, localizer)),
            HeroState.ReadOnly => (named.Count > 0 ? NamesOf(named) : active.Program.Name, localizer["ProgramReadOnlyMessage"].Value),
            _ => (NamesOf(named), ""),
        };

        var hasWorkout = State is HeroState.Ready or HeroState.PartlyDone or HeroState.Done;
        var minutes = named.Sum(s => s.DurationMinutes ?? 0);
        DurationText = hasWorkout && minutes > 0 ? localizer["TodayDurationFormat", minutes].Value : "";
        DayText = State == HeroState.OnBreak && active.Calendar.CurrentBreak is { } pause
            ? localizer["BreakDayFormat", pause.DaysOff(due.Today)].Value
            : Program.DayText;
        ProgressText = hasWorkout && day is { RequiredCount: > 1 }
            ? localizer["TodayProgressFormat", day.RequiredCount - open.Count(s => !s.IsOptional), day.RequiredCount].Value
            : "";
        OptionalText = _next is { IsOptional: true } && State is HeroState.Done or HeroState.Rest ? _next?.CrossAutomationName ?? "" : "";

        SwitchText = _other is not null && State is not (HeroState.ReadOnly or HeroState.OffSchedule or HeroState.OnBreak) ? localizer["TodaySwitchFormat", _other.Name].Value : "";

        var toGo = due.Statuses.Count(s => s.Date >= due.Today && !s.CountsAsRest && s.Progress != DayProgress.Complete);
        ToGoText = toGo > 0 ? localizer.Format("TodayToGo", toGo) : "";
        Streak = Program.CurrentStreak;
        PhotoKey = ProgramPhotos.For(active.Program, workouts);
        AccentColor = active.Program.AccentColor;

        var last = State is HeroState.Ready or HeroState.PartlyDone && _next is { } next
            ? HeadlineResults.LastBefore(headlines, next.WorkoutId, Program.DayIndex)
            : null;
        LastTimeText = last is null ? "" : localizer["TodayLastTimeFormat", MetricFormat.Value(last.Unit, last.Value, units)].Value;
        ResultText = State == HeroState.Done && headlines.Where(h => h.DayIndex == Program.DayIndex).OrderBy(h => h.SessionIndex).FirstOrDefault() is { } result
            ? MetricFormat.Value(result.Unit, result.Value, units)
            : "";

        _resultSession = done.LastOrDefault(s => workouts.GetValueOrDefault(s.WorkoutId) is { HasMetrics: true })?.Index;
        CanLogResults = _resultSession is not null;
        CanUndo = done.Count > 0 && !IsReadOnly;
        CanWatch = _next is { HasStream: true };

        // The next session can change without any of the properties above
        CrossCommand.NotifyCanExecuteChanged();
        SwitchCommand.NotifyCanExecuteChanged();
        UndoCommand.NotifyCanExecuteChanged();
        LogResultsCommand.NotifyCanExecuteChanged();
        WatchCommand.NotifyCanExecuteChanged();
        Updated?.Invoke(this, EventArgs.Empty);
    }

    private void Switch()
    {
        if (_other is { } other)
        {
            _chosen = (Program.DayIndex, other.Index);
            _updateAgain?.Invoke();
        }
    }

    private static HeroState StateOf(DueProgram due) => due switch
    {
        { IsReadOnly: true } => HeroState.ReadOnly,
        { Day: null, IsOnBreak: true } => HeroState.OnBreak,
        { Day: null } => HeroState.OffSchedule,
        { Day.CountsAsRest: true } => HeroState.Rest,
        { Day.Progress: DayProgress.Complete } => HeroState.Done,
        { Day: { } day } when day.CompletedSessions.Any(i => !day.OptionalSessions.Contains(i)) => HeroState.PartlyDone,
        _ => HeroState.Ready,
    };

    private static string NamesOf(IEnumerable<TodaySessionViewModel> sessions) => string.Join(" + ", sessions.Select(s => s.Name));
}
