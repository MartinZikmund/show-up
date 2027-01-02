using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using ShowUp.Core.Catalog;
using ShowUp.Core.Entitlements;
using ShowUp.Core.Localization;
using ShowUp.Core.Marking;
using ShowUp.Core.Messages;
using ShowUp.Core.Navigation;
using ShowUp.Core.Services;
using ShowUp.Core.Storage;
using ShowUp.Core.Tracking;
using ShowUp.Services.Dialogs;
using ShowUp.Services.Settings;

namespace ShowUp.Core.ViewModels;

/// <summary>The paper calendar of the selected enrollment (a switcher picks among several): program weeks as rows, tap a day to cross off its next session.</summary>
public partial class ProgramCalendarViewModel : ViewModelBase
{
    private readonly IStringLocalizer _localizer;
    private readonly IActiveEnrollmentService _enrollments;
    private readonly ICatalogService _catalog;
    private readonly TimeProvider _time;
    private readonly IMessenger _messenger;
    private readonly ICrossingCoordinator _crossing;
    private readonly ICrossMoment _crossMoment;
    private readonly IConfirmationDialogService _confirmation;
    private readonly IDialogService _dialogs;
    private readonly ICalendarPrompts _prompts;
    private readonly IBonusWorkoutDialog _bonusDialog;
    private readonly ISectionNavigator _navigator;
    private readonly IJournalDialogs _journalDialogs;
    private readonly IJournalService _journal;
    private readonly IAppPreferences _preferences;
    private readonly INavigationService _navigation;
    private readonly IEntitlementService _entitlements;
    private readonly ILogger<ProgramCalendarViewModel> _logger;

    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly HashSet<int> _inFlight = [];
    private List<CalendarDayViewModel> _days = [];
    private IReadOnlyList<DayStatus> _statuses = [];
    private IReadOnlyList<CompletedSession> _completions = [];
    private IReadOnlyList<ScheduleDay> _trackDays = [];
    private IReadOnlyDictionary<string, Workout> _workouts = new Dictionary<string, Workout>();
    private ActiveEnrollment? _active;
    private ModeTimeline _modes = new(TrackingMode.Lenient, []);
    private EnrollmentEntity? _rulesFor;
    private int _offeringStruckOut;
    private StrikeTally _strikes = StrikeTally.None;
    private int _checkStruckOut = 1;
    private (Guid EnrollmentId, ScheduleShift Shift)? _undoableShift;
    private BreakUndo? _undoableBreak;
    private string _breakNotice = "";
    private DateTime _loadedAt;
    private bool _syncingSelection;
    private readonly LiveRefresher _live;

    public ProgramCalendarViewModel(
        IStringLocalizer localizer,
        IActiveEnrollmentService enrollments,
        ICatalogService catalog,
        TimeProvider time,
        IMessenger messenger,
        ICrossingCoordinator crossing,
        ICrossMoment crossMoment,
        IConfirmationDialogService confirmation,
        IDialogService dialogs,
        ICalendarPrompts prompts,
        IBonusWorkoutDialog bonusDialog,
        ISectionNavigator navigator,
        IJournalDialogs journalDialogs,
        IJournalService journal,
        IAppPreferences preferences,
        INavigationService navigation,
        IEntitlementService entitlements,
        ILogger<ProgramCalendarViewModel> logger)
    {
        _localizer = localizer;
        _enrollments = enrollments;
        _catalog = catalog;
        _time = time;
        _messenger = messenger;
        _crossing = crossing;
        _crossMoment = crossMoment;
        _confirmation = confirmation;
        _dialogs = dialogs;
        _prompts = prompts;
        _bonusDialog = bonusDialog;
        _navigator = navigator;
        _journalDialogs = journalDialogs;
        _journal = journal;
        _preferences = preferences;
        _navigation = navigation;
        _entitlements = entitlements;
        _logger = logger;
        _live = new(time, logger, "Refreshing the program calendar failed.", RefreshAsync, now => TrackingRules.UntilNextBoundary(now, time.LocalTimeZone));
        PageTitle = localizer["Calendar"];
        ViewMode = preferences.CalendarViewMode;
    }

    /// <summary>One week or the whole calendar; this device remembers it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWeekView), nameof(IsCalendarView))]
    public partial CalendarViewMode ViewMode { get; set; }

    public bool IsWeekView => ViewMode == CalendarViewMode.Week;

    public bool IsCalendarView => !IsWeekView;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviousWeekCommand), nameof(NextWeekCommand))]
    public partial int ShownWeekIndex { get; private set; }

    /// <summary>The week the Week view shows.</summary>
    [ObservableProperty]
    public partial CalendarWeekViewModel? ShownWeek { get; private set; }

    /// <summary>"Mon" to "Sun" above the whole calendar, from the program's first weekday. Empty once a shift moved days between weekdays.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> WeekdayHeaders { get; private set; } = [];

    /// <summary>"26 of 40 done", for the whole program.</summary>
    [ObservableProperty]
    public partial string DoneText { get; private set; } = "";

    /// <summary>"All 8 weeks".</summary>
    [ObservableProperty]
    public partial string AllWeeksText { get; private set; } = "";

    public ObservableCollection<CalendarWeekViewModel> Weeks { get; } = [];

    /// <summary>The week to open on: today's, else the first (not started) or last (over).</summary>
    public int CurrentWeekIndex
    {
        get
        {
            int lastStarted = 0;
            for (int i = 0; i < Weeks.Count; i++)
            {
                if (Weeks[i].Days.Any(d => d.IsToday))
                {
                    return i;
                }

                if (Weeks[i].Days.Any(d => !d.IsFuture))
                {
                    lastStarted = i;
                }
            }

            return lastStarted;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditable))]
    public partial bool HasEnrollment { get; private set; }

    /// <summary>Loaded and there's no enrollment (not shown while the first load runs).</summary>
    [ObservableProperty]
    public partial bool ShowEmptyState { get; private set; }

    [ObservableProperty]
    public partial string ProgramName { get; private set; } = "";

    /// <summary>Every active program, for the switcher.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowProgramSwitcher), nameof(ShowProgramTitle))]
    public partial IReadOnlyList<ProgramOption> Programs { get; private set; } = [];

    [ObservableProperty]
    public partial ProgramOption? SelectedProgram { get; set; }

    public bool ShowProgramSwitcher => Programs.Count > 1;

    /// <summary>With several programs the switcher is the title.</summary>
    public bool ShowProgramTitle => !ShowProgramSwitcher;

    /// <summary>"Schedule shifted by 3 days", with Undo.</summary>
    [ObservableProperty]
    public partial bool ShowShiftNotice { get; set; }

    [ObservableProperty]
    public partial string ShiftNotice { get; private set; } = "";

    /// <summary>On a break, or one starts tomorrow.</summary>
    [ObservableProperty]
    public partial bool HasBreak { get; private set; }

    /// <summary>"Take a break", "I'm back" during one, or "Cancel the break" before it starts.</summary>
    [ObservableProperty]
    public partial string BreakCommandText { get; private set; } = "";

    /// <summary>Pro lapsed and this isn't the primary program: shown, not crossed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditable))]
    public partial bool IsReadOnly { get; private set; }

    public bool IsEditable => HasEnrollment && !IsReadOnly;

    /// <summary>Every required session is crossed: the program can be ended as finished, also when it is read-only.</summary>
    [ObservableProperty]
    public partial bool CanFinish { get; private set; }

    [RelayCommand]
    private async Task FinishAsync()
    {
        if (_active is not { } active || !CanFinish)
        {
            return;
        }

        try
        {
            if (await _enrollments.FinishAsync(active.Id))
            {
                _navigator.NavigateToSection(NavigationSection.History);
            }
        }
        catch (InvalidOperationException)
        {
            // Ended or went read-only under the page: the refresh that follows shows the new state.
            await RefreshAsync();
        }
    }

    /// <summary>Ends the program on screen as stopped, after asking. Read-only ones too: it changes no tracking.</summary>
    [RelayCommand]
    private async Task StopProgramAsync()
    {
        if (_active is not { } active)
        {
            return;
        }

        var text = _localizer["StopProgramMessage"].Value;
        if (!FeatureGate.CanUse(ProFeature.FullHistory, _entitlements.IsPro))
        {
            text += " " + _localizer["StopProgramFreeHistory"].Value;
        }

        var confirmed = await _confirmation.ConfirmDestructiveAsync(
            _localizer["StopProgramTitleFormat", active.Program.Name],
            text,
            _localizer["StopProgramConfirm"],
            _localizer["StopProgramKeep"]);
        if (confirmed != ConfirmationResult.Confirmed)
        {
            return;
        }

        try
        {
            await _live.WriteAsync(() => _enrollments.EndAsync(active.Id, EnrollmentEndReason.Abandoned));
        }
        catch (InvalidOperationException)
        {
            // It ended under us; the refresh shows what's true now.
        }

        await RefreshAsync();
    }

    /// <summary>The selected program's mode today; changed from the header (<see cref="ChangeModeCommand"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStrict))]
    public partial TrackingMode Mode { get; private set; }

    public bool IsStrict => Mode == TrackingMode.Strict;

    [ObservableProperty]
    public partial string ModeText { get; private set; } = "";

    /// <summary>"Tracking mode: Strict", for screen readers (the button may show only its icon).</summary>
    [ObservableProperty]
    public partial string ModeButtonName { get; private set; } = "";

    /// <summary>Three strikes is on for the selected program (docs/three-strikes.md).</summary>
    [ObservableProperty]
    public partial bool HasStrikes { get; private set; }

    /// <summary>Strikes so far, 0-3, for the ●●○ counter.</summary>
    [ObservableProperty]
    public partial int StrikeCount { get; private set; }

    /// <summary>"2 of 3 strikes"; also the counter's accessible name.</summary>
    [ObservableProperty]
    public partial string StrikesText { get; private set; } = "";

    /// <summary>Two strikes: one more miss ends the program.</summary>
    [ObservableProperty]
    public partial bool ShowStrikeWarning { get; private set; }

    [ObservableProperty]
    public partial string StrikeWarningMessage { get; private set; } = "";

    /// <summary>A third strike this device holds back until a sync confirms it (another device may have crossed the day in time).</summary>
    [ObservableProperty]
    public partial bool StrikePending { get; private set; }

    [ObservableProperty]
    public partial int CurrentStreak { get; private set; }

    /// <summary>The program on screen.</summary>
    public Guid? EnrollmentId => _active?.Id;

    private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    // The program's own week start and strikes state, so this device agrees with every other one.
    private TrackingRules Rules => _rulesFor is { } enrollment ? TrackingRules.For(enrollment, _time) : TrackingRules.For(_modes, _time);

    public override void ViewLoaded()
    {
        base.ViewLoaded();
        _live.RunInBackground(LoadAsync);
    }

    public override void ViewUnloaded()
    {
        base.ViewUnloaded();
        Unload();
    }

    /// <summary>Starts listening for tracking changes and midnight, then loads.</summary>
    public async Task LoadAsync()
    {
        if (_live.Activate())
        {
            _messenger.Register<ProgramCalendarViewModel, TrackingChangedMessage>(this, static (r, _) => r._live.OnTrackingChanged());
            _messenger.Register<ProgramCalendarViewModel, JournalChangedMessage>(this, static (r, _) => r._live.OnTrackingChanged());
            _messenger.Register<ProgramCalendarViewModel, DataChangedMessage>(this, static (r, _) =>
            {
                // A sync may have brought a program another device struck out.
                Volatile.Write(ref r._checkStruckOut, 1);
                r._live.OnDataChanged();
            });
            _messenger.Register<ProgramCalendarViewModel, StruckOutMessage>(this, static (r, _) =>
            {
                Volatile.Write(ref r._checkStruckOut, 1);
                r._live.OnDataChanged();
            });
            Volatile.Write(ref _checkStruckOut, 1);
        }

        await RefreshAsync();
    }

    public void Unload()
    {
        _live.Deactivate();
        _messenger.UnregisterAll(this);
    }

    /// <summary>For window activation: the app may have slept through midnight, or through noon closing a strict yesterday.</summary>
    public Task RefreshIfDateChangedAsync() =>
        TrackingRules.CrossedBoundary(_loadedAt, _time.GetLocalNow().DateTime) ? RefreshAsync() : Task.CompletedTask;

    /// <summary>Strikes out what the third strike ended, shows what's true now, then offers a struck-out program's moment.</summary>
    public async Task RefreshAsync()
    {
        await RefreshCoreAsync();
        if (Interlocked.Exchange(ref _checkStruckOut, 0) == 1)
        {
            await OfferStruckOutAsync();
        }
    }

    private async Task RefreshCoreAsync()
    {
        await _refreshGate.WaitAsync();
        try
        {
            _loadedAt = _time.GetLocalNow().DateTime;
            var today = DateOnly.FromDateTime(_loadedAt);
            _live.ScheduleNextChange();

            // Deterministic and idempotent: a day closing (noon, midnight), an uncross or a sync can all bring the third strike.
            // Never in the way of showing the calendar: a failure here is logged and the next refresh tries again.
            try
            {
                IReadOnlyList<Guid> struckOut = [];
                await _live.WriteAsync(async () => struckOut = await _enrollments.StrikeOutAsync());
                if (struckOut.Count > 0)
                {
                    Volatile.Write(ref _checkStruckOut, 1);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Checking three strikes failed.");
            }

            var all = await _enrollments.GetAllAsync();
            var active = await _enrollments.GetSelectedAsync();
            if (active is null)
            {
                ShowNoEnrollment();
                return;
            }

            _workouts = (await _catalog.GetCatalogAsync()).WorkoutsById;
            var completions = await _enrollments.GetCompletionsAsync(active.Id);
            var bonuses = await _enrollments.GetBonusWorkoutsAsync(active.Id);
            var results = (await _journal.GetHeadlineResultsAsync(active.Id)).ToLookup(r => r.DayIndex);
            var statuses = ProgressCalculator.Build(
                active.Track,
                _workouts,
                active.Calendar,
                completions.Select(c => (c.DayIndex, c.SessionIndex)).ToHashSet());

            var isRebuild = _active?.Enrollment.Id != active.Enrollment.Id || _days.Count != statuses.Count;
            var followsToday = isRebuild || ShownWeekIndex == CurrentWeekIndex;
            if (isRebuild)
            {
                _trackDays = _catalog.GetTrackDays(active.Track);
                RebuildWeeks(active.Track, statuses.Count);
            }

            _modes = ModeTimeline.Of(active.Enrollment);
            _rulesFor = active.Enrollment;
            var rules = Rules;
            _strikes = StrikeCalculator.Of(statuses, completions, rules);
            var completionsByDay = completions.ToLookup(c => c.DayIndex);
            var bonusesByDate = bonuses.GroupBy(b => b.Date).ToDictionary(g => g.Key, g => g.Count());
            var pausedBy = active.Calendar.IsOnBreak(today) ? active.Calendar.CurrentBreak : null;
            foreach (var status in statuses)
            {
                _days[status.DayIndex].Update(
                    status,
                    [.. completionsByDay[status.DayIndex]],
                    [.. _trackDays[status.DayIndex].Sessions.Select(s => WorkoutName(s.WorkoutId))],
                    bonusesByDate.GetValueOrDefault(status.Date),
                    today,
                    rules.CanCross(status.Date),
                    _strikes.NumberOf(status.DayIndex),
                    active.Program.AccentColor,
                    ResultText(results[status.DayIndex]),
                    pausedBy: pausedBy);
            }

            UpdateWeeks(active.Calendar, today);
            if (followsToday)
            {
                ShowWeek(CurrentWeekIndex);
            }

            _active = active;
            _statuses = statuses;
            _completions = completions;
            ProgramName = active.Program.Name;
            SyncPrograms(all, active);
            IsReadOnly = _enrollments.IsReadOnly(active);
            await UpdateShiftNoticeAsync(active, statuses, rules);
            HasBreak = active.Calendar.CurrentBreak is not null;
            BreakCommandText = _localizer[active.Calendar.CurrentBreak switch
            {
                null => "BreakTake",
                var b when b.From > today => "BreakCancel",
                _ => "BreakEnd",
            }].Value;
            CanFinish = MilestoneDetector.IsProgramComplete(statuses);
            Mode = rules.Mode;
            ModeText = _localizer[Mode == TrackingMode.Strict ? "TrackingModeStrict" : "TrackingModeLenient"].Value;
            ModeButtonName = _localizer["CalendarTrackingModeFormat", ModeText].Value;
            CurrentStreak = StreakCalculator.Current(statuses, rules);
            HasStrikes = rules.HasStrikes;
            StrikeCount = _strikes.Shown;
            StrikePending = HasStrikes && _strikes.IsStruckOut;
            StrikesText = !HasStrikes ? "" : _localizer[StrikePending ? "StrikesPendingCounterFormat" : "StrikesCounterFormat", StrikeCount].Value;
            ShowStrikeWarning = HasStrikes && StrikeCount == StrikeCalculator.Limit - 1;
            StrikeWarningMessage = _localizer[Mode == TrackingMode.Strict ? "StrikesWarningStrict" : "StrikesWarningLenient"].Value;
            HasEnrollment = true;
            ShowEmptyState = false;
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    /// <summary>Crosses the day's lowest undone session (optional ones too): draw-it-yourself or the auto marker, per the user's style.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task CrossNextAsync(CalendarDayViewModel? day)
    {
        if (day is null || _active is null || day.DayIndex >= _statuses.Count)
        {
            return;
        }

        if (!Rules.CanCross(day.Date) || IsReadOnly)
        {
            day.Refuse(LockReason(day));
            return;
        }

        // A complete day can still have an optional session left to cross.
        if (!day.CanCross || !_inFlight.Add(day.DayIndex))
        {
            return;
        }

        try
        {
            var status = _statuses[day.DayIndex];
            var session = Enumerable.Range(0, status.SessionCount).FirstOrDefault(i => !status.CompletedSessions.Contains(i), -1);
            if (session < 0)
            {
                return;
            }

            var dayCompletions = _completions.Where(c => c.DayIndex == day.DayIndex).ToList();
            await _crossing.CrossAsync(
                new CrossTarget(_active.Id, day.DayIndex, session, SessionName(day.DayIndex, session), day.IsToday, day.Seed, status, _statuses, dayCompletions, Rules),
                new CrossHooks(_live.WriteAsync, RefreshAsync, animate => day.AnimateMarks = animate));
        }
        catch (InvalidOperationException)
        {
            // The day closed (a strict yesterday at noon) or the enrollment ended under us; show what's true now.
            await RefreshAsync();
            if (!Rules.CanCross(day.Date))
            {
                await _dialogs.ShowAsync(_localizer["CrossTooLateTitle"], _localizer["CrossTooLateMessage"]);
            }
        }
        finally
        {
            day.AnimateMarks = true;
            _inFlight.Remove(day.DayIndex);
        }
    }

    private string LockReason(CalendarDayViewModel day) =>
        IsReadOnly ? _localizer["ProgramReadOnlyMessage"]
        : day is { IsPaused: true, IsFuture: true } ? _localizer["BreakDayLocked"]
        : day.IsFuture ? _localizer["CalendarLockedUntilFormat", CalendarDayViewModel.FormatDate(day.Date, _localizer)]
        : _localizer["CalendarLockedStrictFormat", CalendarDayViewModel.FormatDate(day.Date.AddDays(1), _localizer)];

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task UncrossLastAsync(CalendarDayViewModel? day)
    {
        if (day is null || _active is not { } active || IsReadOnly || day.DayIndex >= _statuses.Count
            || _statuses[day.DayIndex].CompletedSessions.Count == 0 || !_inFlight.Add(day.DayIndex))
        {
            return;
        }

        try
        {
            var session = _statuses[day.DayIndex].CompletedSessions.Max();
            var (message, strikes) = UncrossPrompt.For(_statuses, _completions, Rules, day.DayIndex, session);
            var confirmed = await _confirmation.ConfirmDestructiveAsync(
                _localizer["UncrossConfirmTitle"],
                _localizer[message, day.DayNumber, SessionName(day.DayIndex, session), strikes],
                _localizer["CalendarUncross"],
                _localizer["UncrossKeep"]);
            if (confirmed != ConfirmationResult.Confirmed)
            {
                return;
            }

            await _live.WriteAsync(() => _enrollments.UncrossAsync(active.Id, day.DayIndex, session));
            await RefreshAsync();
        }
        catch (InvalidOperationException)
        {
            await RefreshAsync();
        }
        finally
        {
            _inFlight.Remove(day.DayIndex);
        }
    }

    [RelayCommand]
    private async Task LogBonusAsync(CalendarDayViewModel? day)
    {
        if (day is null || day.IsFuture || await _bonusDialog.ShowAsync(day.Date) is not { } entry)
        {
            return;
        }

        BonusWorkoutEntity? logged = null;
        try
        {
            await _live.WriteAsync(async () => logged = await _enrollments.LogBonusAsync(entry.WorkoutId, entry.Title, entry.Date, entry.DurationMinutes));
        }
        catch (InvalidOperationException)
        {
            // The enrollment ended under us; the refresh shows what's true now.
        }

        await RefreshAsync();
        if (logged?.WorkoutId is { } id && _workouts.GetValueOrDefault(id) is { HasMetrics: true })
        {
            await _journalDialogs.LogBonusResultsAsync(logged);
        }
    }

    /// <summary>A crossed day's sheet: sessions, notes, results, bonus workouts and uncross.</summary>
    [RelayCommand]
    private async Task OpenDayAsync(CalendarDayViewModel? day)
    {
        if (day is null || _active is null)
        {
            return;
        }

        await _journalDialogs.ShowDayAsync(_active.Id, day.DayIndex);
        await RefreshAsync();
    }

    [RelayCommand]
    private Task EditProgramNoteAsync() => _active is null ? Task.CompletedTask : _journalDialogs.EditProgramNoteAsync(_active.Id);

    [RelayCommand]
    private void OpenPro() => _navigation.Navigate<ProViewModel>();

    /// <summary>Shows another active program; the choice is remembered (and synced).</summary>
    public async Task SelectProgramAsync(ProgramOption? option)
    {
        if (option is null || option.Id == _active?.Id)
        {
            return;
        }

        try
        {
            await _live.WriteAsync(() => _enrollments.SelectAsync(option.Id));
        }
        catch (InvalidOperationException)
        {
            // It ended under us; the refresh shows what's true now.
        }

        await RefreshAsync();
    }

    partial void OnSelectedProgramChanged(ProgramOption? value)
    {
        if (!_syncingSelection)
        {
            _live.RunInBackground(() => SelectProgramAsync(value));
        }
    }

    [RelayCommand]
    private void OpenResults()
    {
        if (_active is not null)
        {
            _navigation.Navigate<ProgramResultsViewModel>();
        }
    }

    /// <summary>Pushes the rest of the program back from today; crossed days stay put. Strict won't shift over a missed day.</summary>
    [RelayCommand]
    private async Task ShiftScheduleAsync()
    {
        if (_active is not { } active || IsReadOnly)
        {
            return;
        }

        if (HasBreak)
        {
            await _dialogs.ShowAsync(_localizer["BreakTitle"], _localizer["BreakNoShift"]);
            return;
        }

        if (!Rules.CanShift(_statuses))
        {
            await _dialogs.ShowAsync(_localizer["ShiftStrictTitle"], _localizer["ShiftStrictMessage"]);
            return;
        }

        var shifts = active.Calendar.Shifts;
        if (await _prompts.AskShiftAsync(shifts, Rules.CanRemoveLatestShift(active.Calendar, _statuses)) is not { } answer)
        {
            return;
        }

        if (answer.RemoveLatest)
        {
            await RemoveShiftAsync(active.Id, shifts[^1]);
            return;
        }

        try
        {
            await _live.WriteAsync(() => _enrollments.ShiftAsync(active.Id, Today, answer.Days));
            _undoableBreak = null;
            _undoableShift = (await _enrollments.GetAsync(active.Id))?.Calendar.Shifts.LastOrDefault() is { } shift ? (active.Id, shift) : null;
        }
        catch (InvalidOperationException)
        {
            // Nothing left to shift: every remaining day is crossed, or the program is over.
            await _dialogs.ShowAsync(_localizer["ShiftFailedTitle"], _localizer["ShiftFailedMessage"]);
        }

        await RefreshAsync();
    }

    /// <summary>Takes a break for every running program, or ends the one that's on.</summary>
    [RelayCommand]
    private async Task ToggleBreakAsync()
    {
        if (HasBreak)
        {
            await _live.WriteAsync(_enrollments.EndBreakAsync);
            await RefreshAsync();
            return;
        }

        if (await _enrollments.GetBreakOfferAsync() is not { } offer)
        {
            await _dialogs.ShowAsync(_localizer["BreakUnavailableTitle"], _localizer["BreakUnavailableMessage"]);
            return;
        }

        if (await _prompts.AskBreakAsync(offer) is not { } answer)
        {
            return;
        }

        try
        {
            await _live.WriteAsync(async () => _undoableBreak = await _enrollments.TakeBreakAsync(answer.From, answer.Until));
            _breakNotice = answer.Until is { } until
                ? _localizer["BreakDonePlannedFormat", answer.From.ToShortDayMonth(), until.ToShortDayMonth()].Value
                : _localizer["BreakDoneOpenFormat", answer.From.ToShortDayMonth()].Value;
            _undoableShift = null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException)
        {
            // Midnight passed, or another device changed the program, while the dialog was open.
            await _dialogs.ShowAsync(_localizer["BreakUnavailableTitle"], _localizer["BreakUnavailableMessage"]);
        }

        await RefreshAsync();
    }

    private async Task UndoBreakAsync(BreakUndo undo)
    {
        _undoableBreak = null;
        try
        {
            await _live.WriteAsync(() => _enrollments.UndoBreakAsync(undo));
        }
        catch (InvalidOperationException)
        {
            await _dialogs.ShowAsync(_localizer["BreakUndoFailedTitle"], _localizer["BreakUndoFailedMessage"]);
        }

        await RefreshAsync();
    }

    [RelayCommand]
    private Task UndoShiftAsync() => _undoableBreak is { } pause ? UndoBreakAsync(pause) : _undoableShift is { } undo ? RemoveShiftAsync(undo.EnrollmentId, undo.Shift) : Task.CompletedTask;

    private async Task RemoveShiftAsync(Guid enrollmentId, ScheduleShift shift)
    {
        try
        {
            await _live.WriteAsync(() => _enrollments.RemoveLatestShiftAsync(enrollmentId, shift));
        }
        catch (InvalidOperationException)
        {
            // A moved day was crossed, or a day closed, since the button was shown.
            await _dialogs.ShowAsync(_localizer["ShiftRemoveFailedTitle"], _localizer["ShiftRemoveBlocked"]);
        }

        await RefreshAsync();
    }

    partial void OnShowShiftNoticeChanged(bool value)
    {
        if (!value)
        {
            _undoableBreak = null;
            _undoableShift = null;
        }
    }

    // Undo goes away by itself once it can't work: another shift, a moved day crossed, another program.
    private async Task UpdateShiftNoticeAsync(ActiveEnrollment active, IReadOnlyList<DayStatus> statuses, TrackingRules rules)
    {
        if (_undoableBreak is { } pause && await _enrollments.CanUndoBreakAsync(pause))
        {
            ShiftNotice = _breakNotice;
            ShowShiftNotice = true;
            return;
        }

        _undoableBreak = null;
        if (_undoableShift is { } undo && undo.EnrollmentId == active.Id && !IsReadOnly
            && active.Calendar.Shifts.LastOrDefault() == undo.Shift && rules.CanRemoveLatestShift(active.Calendar, statuses))
        {
            ShiftNotice = _localizer.Format("ShiftDone", undo.Shift.Days);
            ShowShiftNotice = true;
        }
        else
        {
            _undoableShift = null;
            ShowShiftNotice = false;
        }
    }

    /// <summary>Strict or lenient from today on (earlier days keep the result they had), and three strikes on or, before any strike, off.</summary>
    [RelayCommand]
    private async Task ChangeModeAsync()
    {
        TrackingChoice current = new(Mode, HasStrikes);
        if (_active is not { } active || IsReadOnly
            || await _prompts.AskTrackingAsync(current, canTurnOffStrikes: _strikes.Count == 0) is not { } choice || choice == current)
        {
            return;
        }

        try
        {
            if (choice.Mode != current.Mode)
            {
                await _live.WriteAsync(() => _enrollments.SetModeAsync(active.Id, choice.Mode));
            }

            if (choice.Strikes != current.Strikes)
            {
                await _live.WriteAsync(() => _enrollments.SetStrikesAsync(active.Id, choice.Strikes));
            }
        }
        catch (InvalidOperationException)
        {
            // Ended or went read-only under the page; the refresh shows what's true now.
        }

        await RefreshAsync();
    }

    [RelayCommand]
    private void BrowsePrograms() => _navigator.NavigateToSection(NavigationSection.Programs);

    private void ShowNoEnrollment()
    {
        _active = null;
        ShowShiftNotice = false;
        HasBreak = false;
        BreakCommandText = "";
        _days = [];
        _statuses = [];
        _completions = [];
        Weeks.Clear();
        ProgramName = "";
        _syncingSelection = true;
        Programs = [];
        SelectedProgram = null;
        _syncingSelection = false;
        IsReadOnly = false;
        CanFinish = false;
        _modes = new(TrackingMode.Lenient, []);
        _rulesFor = null;
        _strikes = StrikeTally.None;
        HasStrikes = false;
        StrikeCount = 0;
        StrikesText = "";
        ShowStrikeWarning = false;
        StrikePending = false;
        Mode = TrackingMode.Lenient;
        ModeText = "";
        ModeButtonName = "";
        CurrentStreak = 0;
        HasEnrollment = false;
        ShowEmptyState = true;
    }

    // The calm "Struck out" moment, once per program (any device), with Start again and, when a break could have saved
    // it, "I was sick or away". It counts as shown once it's dismissed or answered, so a moment closed by a crash shows again.
    private async Task OfferStruckOutAsync()
    {
        if (Interlocked.Exchange(ref _offeringStruckOut, 1) == 1)
        {
            return;
        }

        StruckOutProgram? struck;
        try
        {
            struck = await _enrollments.GetStruckOutAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Looking for a struck-out program failed.");
            struck = null;
        }

        if (struck is not { Strikes.Final: { } final })
        {
            Volatile.Write(ref _offeringStruckOut, 0);
            return;
        }

        var workouts = (await _catalog.GetCatalogAsync()).WorkoutsById;
        var days = _catalog.GetTrackDays(struck.Program.Track);
        var title = final.DayIndex < days.Count
            ? string.Join(" + ", days[final.DayIndex].Sessions.Select(s => workouts.TryGetValue(s.WorkoutId, out var w) ? w.Name : s.WorkoutId))
            : struck.Program.Program.Name;
        var failedId = struck.Program.Id;
        CrossMomentInfo info = new(
            final.DayIndex + 1,
            struck.Statuses.Count,
            title,
            StrokesBefore: 0,
            StrokesAfter: 0,
            Seed: final.DayIndex,
            SessionsDone: 0,
            SessionsRequired: final.RequiredCount,
            CurrentStreak: 0,
            StartAgain: () => StartAgainAsync(failedId));
        _live.RunInBackground(async () =>
        {
            try
            {
                bool excuses, kept, pending;
                do
                {
                    // Asked again each time round: the days a break can reach change at midnight
                    var offer = await _enrollments.GetStruckOutBreakOfferAsync(failedId);
                    excuses = kept = false;
                    pending = true;
                    await _crossMoment.ShowAsync(offer is null ? info : info with { Excuse = () => excuses = true });
                    if (excuses && offer is not null)
                    {
                        kept = await KeepStruckOutAsync(failedId, offer);

                        // A sync may have reopened it or started it again while the dialog was open
                        pending = !kept && (await _enrollments.GetStruckOutAsync())?.Program.Id == failedId;
                    }
                }
                while (excuses && pending);

                if (!pending)
                {
                    await RefreshAsync();
                }
                else
                {
                    await _enrollments.MarkStruckOutShownAsync(failedId, startedAgain: false);
                }
            }
            finally
            {
                Volatile.Write(ref _offeringStruckOut, 0);
            }
        });
    }

    /// <returns>False when the user thought better of it, or it can't be done any more.</returns>
    private async Task<bool> KeepStruckOutAsync(Guid failedId, BreakOffer offer)
    {
        if (await _prompts.AskBreakAsync(offer) is not { } answer)
        {
            return false;
        }

        try
        {
            await _live.WriteAsync(() => _enrollments.KeepStruckOutAsync(failedId, answer.From, answer.Until));
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException)
        {
            _logger.LogWarning(ex, "Keeping struck-out enrollment {EnrollmentId} failed.", failedId);
            await _dialogs.ShowAsync(_localizer["StruckOutKeepFailedTitle"], _localizer["StruckOutKeepFailedMessage"]);
            return false;
        }
    }

    private async Task StartAgainAsync(Guid failedId)
    {
        try
        {
            await _live.WriteAsync(() => _enrollments.StartAgainAsync(failedId));
        }
        catch (InvalidOperationException ex)
        {
            // Free with another program running, or the program is gone: Programs is where to pick what's next.
            _logger.LogWarning(ex, "Starting struck-out enrollment {EnrollmentId} again failed.", failedId);
            _navigator.NavigateToSection(NavigationSection.Programs);
            return;
        }

        await RefreshAsync();
    }

    partial void OnViewModeChanged(CalendarViewMode value) => _preferences.CalendarViewMode = value;

    private bool CanShowPreviousWeek() => ShownWeekIndex > 0;

    private bool CanShowNextWeek() => ShownWeekIndex < Weeks.Count - 1;

    [RelayCommand(CanExecute = nameof(CanShowPreviousWeek))]
    private void PreviousWeek() => ShowWeek(ShownWeekIndex - 1);

    [RelayCommand(CanExecute = nameof(CanShowNextWeek))]
    private void NextWeek() => ShowWeek(ShownWeekIndex + 1);

    [RelayCommand]
    private void OpenWeek(CalendarWeekViewModel? week)
    {
        if (week is not null && Weeks.IndexOf(week) is >= 0 and var index)
        {
            ShowWeek(index);
            ViewMode = CalendarViewMode.Week;
        }
    }

    private void ShowWeek(int index)
    {
        ShownWeekIndex = index;
        ShownWeek = Weeks.ElementAtOrDefault(index);
        foreach (var week in Weeks)
        {
            week.IsShown = week == ShownWeek;
        }

        // The number of weeks can change without the index
        PreviousWeekCommand.NotifyCanExecuteChanged();
        NextWeekCommand.NotifyCanExecuteChanged();
    }

    private void UpdateWeeks(EnrollmentCalendar calendar, DateOnly today)
    {
        CalendarWeeks.Update(Weeks, _localizer, calendar, today);
        DoneText = CalendarWeeks.DoneOf([.. _days.Where(d => !d.IsRestDay)], _localizer);
        AllWeeksText = _localizer.Format("CalendarAllWeeks", Weeks.Count);
        IReadOnlyList<string> headers = CalendarWeeks.HeadersOf(Weeks);
        if (!WeekdayHeaders.SequenceEqual(headers))
        {
            WeekdayHeaders = headers;
        }
    }

    private void SyncPrograms(IReadOnlyList<ActiveEnrollment> all, ActiveEnrollment selected)
    {
        _syncingSelection = true;
        try
        {
            List<ProgramOption> options = [.. all.Select(e => new ProgramOption(e.Id, e.Program.Name))];
            if (!Programs.SequenceEqual(options))
            {
                Programs = options;
            }

            SelectedProgram = Programs.FirstOrDefault(o => o.Id == selected.Id);
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private void RebuildWeeks(ProgramTrack track, int dayCount)
    {
        _days = [.. Enumerable.Range(0, dayCount).Select(i => new CalendarDayViewModel(i, _localizer))];
        Weeks.Clear();
        foreach (var week in CalendarWeeks.Build(track, _days, _localizer, OpenWeekCommand))
        {
            Weeks.Add(week);
        }
    }

    // A day with two logged sessions has room for one number: the first
    private string ResultText(IEnumerable<HeadlineResult> results) =>
        results.OrderBy(r => r.SessionIndex).FirstOrDefault() is { } first ? MetricFormat.Value(first.Unit, first.Value, _preferences.UnitSystem) : "";

    private string SessionName(int dayIndex, int session) => WorkoutName(_trackDays[dayIndex].Sessions[session].WorkoutId);

    private string WorkoutName(string workoutId) => _workouts.TryGetValue(workoutId, out var workout) ? workout.Name : workoutId;
}
