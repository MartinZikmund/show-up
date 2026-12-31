using System.Globalization;
using Microsoft.Extensions.Logging;
using ShowUp.Core.Catalog;
using ShowUp.Core.Storage;
using ShowUp.Core.Tracking;
using ShowUp.Services;
using ShowUp.Services.Settings;

namespace ShowUp.Core.ViewModels;

public sealed partial class DaySessionViewModel : ObservableObject
{
    private readonly string _initialNote;

    internal DaySessionViewModel(SessionJournal session, ResultsEditorViewModel? results, string optionalFormat, bool isLocked = false, Func<Uri, Task>? launch = null)
    {
        StreamUri = LinkRules.AsOpenable(session.StreamUrl);
        WatchCommand = new AsyncRelayCommand(() => StreamUri is { } uri && launch is not null ? launch(uri) : Task.CompletedTask);
        IsLocked = isLocked;
        Index = session.SessionIndex;
        Name = session.IsOptional ? string.Format(CultureInfo.CurrentCulture, optionalFormat, session.Name) : session.Name;
        IsDone = session.IsDone;
        Note = _initialNote = session.Note;
        Results = results;
    }

    public int Index { get; }

    public string Name { get; }

    /// <summary>This workout on the publisher's streaming service, when the catalog has it.</summary>
    public Uri? StreamUri { get; }

    public bool HasStream => StreamUri is not null;

    public IAsyncRelayCommand WatchCommand { get; }

    public ResultsEditorViewModel? Results { get; }

    public IReadOnlyList<MetricInputViewModel> Inputs => Results?.Inputs ?? [];

    public bool HasResults => Results is not null;

    public string NoteAutomationId => $"DayDetailSessionNote_{Index}";

    public string UncrossAutomationId => $"DayDetailUncross_{Index}";

    public string UndoAutomationId => $"DayDetailUndoUncross_{Index}";

    /// <summary>The enrollment is read-only (ended, or Pro lapsed): no uncross, no edits.</summary>
    public bool IsLocked { get; }

    public bool IsEditable => !IsLocked;

    public bool ShowsNote => IsEditable || _initialNote.Length > 0;

    /// <summary>Crossed off when the sheet opened.</summary>
    public bool IsDone { get; }

    /// <summary>Marked to uncross; applied on Save, dropped on Cancel.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsCrossed), nameof(CanUncross), nameof(ShowsFinalUncrossWarning), nameof(ShowsStrikeWarning))]
    public partial bool PendingUncross { get; internal set; }

    /// <summary>The day is past what its mode lets be crossed (a closed strict day): uncrossed, it stays empty.</summary>
    public bool CannotCrossAgain { get; internal set; }

    public bool ShowsFinalUncrossWarning => PendingUncross && CannotCrossAgain && StrikeWarning.Length == 0;

    /// <summary>"Uncrossing this makes it strike 2 of 3." when uncrossing it adds a strike (docs/three-strikes.md); empty otherwise.</summary>
    public string StrikeWarning { get; internal set; } = "";

    public bool ShowsStrikeWarning => PendingUncross && StrikeWarning.Length > 0;

    public bool ShowsCrossed => IsDone && !PendingUncross;

    public bool CanUncross => IsDone && !PendingUncross && !IsLocked;

    [ObservableProperty]
    public partial string Note { get; set; }

    internal bool NoteChanged => Note.Trim() != _initialNote;
}

public sealed class DayBonusViewModel(BonusWorkoutEntity bonus, ResultsEditorViewModel? results, bool isEditable = true)
{
    public BonusWorkoutEntity Bonus { get; } = bonus;

    public string Title => Bonus.Title;

    public bool IsEditable { get; } = isEditable;

    public ResultsEditorViewModel? Results { get; } = results;

    public IReadOnlyList<MetricInputViewModel> Inputs => Results?.Inputs ?? [];

    public bool HasResults => Results is not null;
}

/// <summary>One day of the calendar: its sessions with notes and results, the day's note and its bonus workouts. Saved on <see cref="SaveAsync"/>.</summary>
public sealed partial class DayDetailViewModel(
    IJournalService journal,
    IActiveEnrollmentService enrollments,
    IStringLocalizer localizer,
    IAppPreferences preferences,
    ILauncherService launcher,
    TimeProvider time,
    ILogger<DayDetailViewModel> logger) : ObservableObject
{
    private string _initialDayNote = "";

    public int DayIndex { get; private set; } = -1;

    public Guid EnrollmentId { get; private set; }

    /// <summary>Pro lapsed and this isn't the primary program: shown, not edited.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditable))]
    public partial bool IsReadOnly { get; private set; }

    public bool IsEditable => !IsReadOnly;

    /// <summary>Read-only because Pro lapsed, not because the program ended.</summary>
    [ObservableProperty]
    public partial bool ShowsProNote { get; private set; }

    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    [ObservableProperty]
    public partial string DateLabel { get; private set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<DaySessionViewModel> Sessions { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBonuses))]
    public partial IReadOnlyList<DayBonusViewModel> Bonuses { get; private set; } = [];

    [ObservableProperty]
    public partial string DayNote { get; set; } = "";

    /// <summary>False when it's empty and can't be written.</summary>
    [ObservableProperty]
    public partial bool ShowsDayNote { get; private set; }

    [ObservableProperty]
    public partial bool CanSave { get; private set; }

    public bool HasBonuses => Bonuses.Count > 0;

    /// <returns>False when the enrollment is gone or has no such day.</returns>
    public async Task<bool> LoadAsync(Guid enrollmentId, int dayIndex)
    {
        if ((await enrollments.GetAsync(enrollmentId) ?? await enrollments.GetEndedAsync(enrollmentId)) is not { } active || await journal.GetDayAsync(enrollmentId, dayIndex) is not { } day)
        {
            return false;
        }

        var metric = preferences.UnitSystem;
        EnrollmentId = enrollmentId;
        ShowsProNote = active.Enrollment.EndedAt is null && enrollments.IsReadOnly(active);
        IsReadOnly = active.Enrollment.EndedAt is not null || ShowsProNote;
        DayIndex = dayIndex;
        Title = localizer["CalendarDayNumberFormat", dayIndex + 1];
        DateLabel = day.Date.ToString("D", CultureInfo.CurrentCulture);
        var optional = localizer["ProgramOptionalFormat"].Value;
        var cannotCrossAgain = !TrackingRules.For(active, time).CanCross(day.Date);
        Sessions =
        [
            .. day.Sessions.Select(s => new DaySessionViewModel(s, s.Results is { } r ? new ResultsEditorViewModel(r, localizer, metric) : null, optional, IsReadOnly, launcher.LaunchUriAsync)
            {
                CannotCrossAgain = cannotCrossAgain,
            }),
        ];
        foreach (var session in Sessions.Where(s => s.IsDone))
        {
            var strikes = await enrollments.StrikesAfterUncrossAsync(enrollmentId, dayIndex, session.Index);
            session.StrikeWarning = strikes == 0 ? ""
                : strikes >= StrikeCalculator.Limit ? localizer["DayDetailUncrossStrikeOut"].Value
                : localizer["DayDetailUncrossStrikeFormat", strikes].Value;
        }

        Bonuses = [.. day.Bonuses.Select(b => new DayBonusViewModel(b.Bonus, b.Results is { } r ? new ResultsEditorViewModel(r, localizer, metric) : null, IsEditable))];
        DayNote = _initialDayNote = day.Note;
        ShowsDayNote = IsEditable || day.Note.Length > 0;

        foreach (var input in Editors().SelectMany(e => e.Inputs))
        {
            input.PropertyChanged += (_, _) => UpdateCanSave();
        }

        UpdateCanSave();
        return true;
    }

    /// <summary>Marks a crossed session to uncross on Save, or takes that back.</summary>
    [RelayCommand]
    private void ToggleUncross(DaySessionViewModel? session)
    {
        if (DayIndex >= 0 && !IsReadOnly && session is { IsDone: true })
        {
            session.PendingUncross = !session.PendingUncross;
        }
    }

    public async Task SaveAsync()
    {
        if (DayIndex < 0 || !CanSave || IsReadOnly)
        {
            return;
        }

        foreach (var session in Sessions.Where(s => s.PendingUncross))
        {
            try
            {
                await enrollments.UncrossAsync(EnrollmentId, DayIndex, session.Index);
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Uncrossing day {Day} session {Session} failed.", DayIndex, session.Index);
            }
        }

        DayEdit edit = new(
            DayNote.Trim() != _initialDayNote ? DayNote : null,
            Sessions.Where(s => s.NoteChanged).ToDictionary(s => s.Index, s => s.Note),
            [.. Editors().Where(e => e.Changes.Count > 0).Select(e => new ResultsEdit(e.Sheet.Target, e.Changes))]);
        await journal.SaveDayAsync(EnrollmentId, DayIndex, edit);
    }

    private IEnumerable<ResultsEditorViewModel> Editors() =>
        Sessions.Select(s => s.Results).Concat(Bonuses.Select(b => b.Results)).OfType<ResultsEditorViewModel>();

    private void UpdateCanSave() => CanSave = Editors().All(e => e.IsValid);
}
