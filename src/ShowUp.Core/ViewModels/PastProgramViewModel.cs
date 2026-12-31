using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using ShowUp.Core.Catalog;
using ShowUp.Core.Localization;
using ShowUp.Core.Messages;
using ShowUp.Core.Services;
using ShowUp.Core.Tracking;
using ShowUp.Services.Settings;

namespace ShowUp.Core.ViewModels;

/// <summary>The calendar of a program that ended, opened from History: every week as it stood at the end, to look at only.</summary>
public partial class PastProgramViewModel : ViewModelBase
{
    private readonly IActiveEnrollmentService _enrollments;
    private readonly ICatalogService _catalog;
    private readonly IJournalService _journal;
    private readonly IJournalDialogs _journalDialogs;
    private readonly INavigationService _navigation;
    private readonly IMessenger _messenger;
    private readonly IStringLocalizer _localizer;
    private readonly IAppPreferences _preferences;
    private readonly TimeProvider _time;
    private readonly LiveRefresher _live;
    private readonly SemaphoreSlim _loadGate = new(1, 1);
    private Guid _enrollmentId;

    public PastProgramViewModel(
        IActiveEnrollmentService enrollments,
        ICatalogService catalog,
        IJournalService journal,
        IJournalDialogs journalDialogs,
        INavigationService navigation,
        IMessenger messenger,
        IStringLocalizer localizer,
        IAppPreferences preferences,
        TimeProvider time,
        ILogger<PastProgramViewModel> logger)
    {
        _enrollments = enrollments;
        _catalog = catalog;
        _journal = journal;
        _journalDialogs = journalDialogs;
        _navigation = navigation;
        _messenger = messenger;
        _localizer = localizer;
        _preferences = preferences;
        _time = time;
        _live = new(time, logger, "Loading a past program failed.", LoadAsync, now => now.Date.AddDays(1) - now.DateTime);
    }

    public ObservableCollection<CalendarWeekViewModel> Weeks { get; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<string> WeekdayHeaders { get; private set; } = [];

    /// <summary>"Finished", "Stopped" or "Struck out".</summary>
    [ObservableProperty]
    public partial string StatusText { get; private set; } = "";

    [ObservableProperty]
    public partial string DatesText { get; private set; } = "";

    /// <summary>"26 of 40 done".</summary>
    [ObservableProperty]
    public partial string DoneText { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    public partial string Note { get; private set; } = "";

    public bool HasNote => Note.Length > 0;

    public override void OnNavigatedTo(object? parameter)
    {
        base.OnNavigatedTo(parameter);
        _enrollmentId = parameter as Guid? ?? Guid.Empty;
    }

    public override void ViewLoaded()
    {
        base.ViewLoaded();
        if (_live.Activate())
        {
            _messenger.Register<PastProgramViewModel, TrackingChangedMessage>(this, static (r, _) => r._live.OnTrackingChanged());
            _messenger.Register<PastProgramViewModel, DataChangedMessage>(this, static (r, _) => r._live.OnDataChanged());
        }

        _live.RunInBackground(LoadAsync);
    }

    public override void ViewUnloaded()
    {
        base.ViewUnloaded();
        _live.Deactivate();
        _messenger.UnregisterAll(this);
    }

    public async Task LoadAsync()
    {
        await _loadGate.WaitAsync();
        try
        {
            await LoadCoreAsync();
        }
        finally
        {
            _loadGate.Release();
        }
    }

    private async Task LoadCoreAsync()
    {
        if (await _enrollments.GetEndedAsync(_enrollmentId) is not { } record)
        {
            // Removed, or reopened after a strike out, on another device.
            _navigation.GoBack();
            return;
        }

        var workouts = (await _catalog.GetCatalogAsync()).WorkoutsById;
        var completions = await _enrollments.GetHistoryCompletionsAsync(record.Id);
        var bonuses = await _enrollments.GetBonusWorkoutsAsync(record.Calendar.DateOf(0), record.Calendar.DateOf(record.Calendar.DayCount - 1));
        var results = (await _journal.GetHeadlineResultsAsync(record.Id)).ToLookup(r => r.DayIndex);
        var note = await _journal.GetProgramNoteAsync(record.Id);
        var statuses = ProgressCalculator.Build(record.Track, workouts, record.Calendar, completions.Select(c => (c.DayIndex, c.SessionIndex)).ToHashSet());
        var rules = TrackingRules.AtEnd(record.Enrollment, _time);
        var strikes = StrikeCalculator.Of(statuses, completions, rules);

        var trackDays = _catalog.GetTrackDays(record.Track);
        var completionsByDay = completions.ToLookup(c => c.DayIndex);
        var bonusesByDate = bonuses.CountBy(b => b.Date).ToDictionary();
        var days = Weeks.SelectMany(w => w.Days).ToList();
        var isRebuild = days.Count != statuses.Count;
        if (isRebuild)
        {
            days = [.. statuses.Select(s => new CalendarDayViewModel(s.DayIndex, _localizer))];
        }

        foreach (var status in statuses)
        {
            days[status.DayIndex].Update(
                status,
                [.. completionsByDay[status.DayIndex]],
                [.. trackDays[status.DayIndex].Sessions.Select(s => workouts.GetValueOrDefault(s.WorkoutId)?.Name ?? s.WorkoutId)],
                bonusesByDate.GetValueOrDefault(status.Date),
                rules.Today,
                canCross: false,
                strikes.NumberOf(status.DayIndex),
                record.Program.AccentColor,
                results[status.DayIndex].OrderBy(r => r.SessionIndex).FirstOrDefault() is { } first ? MetricFormat.Value(first.Unit, first.Value, _preferences.UnitSystem) : "",
                ended: true);
        }

        if (isRebuild)
        {
            Weeks.Clear();
            foreach (var week in CalendarWeeks.Build(record.Track, days, _localizer))
            {
                Weeks.Add(week);
            }
        }

        CalendarWeeks.Update(Weeks, _localizer, record.Calendar, rules.Today);
        WeekdayHeaders = CalendarWeeks.HeadersOf(Weeks);
        PageTitle = record.Program.Name;
        StatusText = _localizer["HistoryStatus" + HistoryProgramViewModel.StatusOf(record.Enrollment)].Value;
        DatesText = HistoryProgramViewModel.DatesOf(record, _localizer, _time);
        DoneText = CalendarWeeks.DoneOf([.. days.Where(d => !d.IsRestDay)], _localizer);
        Note = note;
    }

    [RelayCommand]
    private void GoBack() => _navigation.GoBack();

    [RelayCommand]
    private Task OpenDayAsync(CalendarDayViewModel? day) =>
        day is null ? Task.CompletedTask : _journalDialogs.ShowDayAsync(_enrollmentId, day.DayIndex);
}
