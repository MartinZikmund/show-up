using ShowUp.Core.Catalog;
using ShowUp.Core.Localization;
using ShowUp.Core.Services;

namespace ShowUp.Core.ViewModels;

/// <summary>
/// State of the "add a program you finished" dialog. Picking a track fits the start to its length before the end date;
/// other dates are allowed with a warning. The end is never after today or before the start.
/// </summary>
public sealed partial class FinishedProgramDialogViewModel : ObservableObject
{
    private readonly Func<ProgramTrack, int> _trackDays;
    private readonly IStringLocalizer _localizer;
    private bool _startPicked;

    public FinishedProgramDialogViewModel(IEnumerable<WorkoutProgram> programs, Func<ProgramTrack, int> trackDays, DateOnly today, IStringLocalizer localizer)
    {
        _trackDays = trackDays;
        _localizer = localizer;
        Programs = [.. programs.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
        Today = today;
        EndDate = today;
        StartDate = today;
    }

    public DateOnly Today { get; }

    public IReadOnlyList<WorkoutProgram> Programs { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Tracks), nameof(ShowTrackSelector), nameof(CanSave))]
    public partial WorkoutProgram? SelectedProgram { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrackDays), nameof(ShowSpanWarning), nameof(SpanWarningText), nameof(CanSave))]
    public partial ProgramTrack? SelectedTrack { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDateError), nameof(ShowSpanWarning), nameof(SpanWarningText), nameof(CanSave))]
    public partial DateOnly StartDate { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDateError), nameof(ShowSpanWarning), nameof(SpanWarningText), nameof(CanSave))]
    public partial DateOnly EndDate { get; set; }

    public IReadOnlyList<ProgramTrack> Tracks => SelectedProgram?.Tracks ?? [];

    public bool ShowTrackSelector => Tracks.Count > 1;

    public int TrackDays => SelectedTrack is { } track ? _trackDays(track) : 0;

    public bool HasDateError => EndDate < StartDate;

    /// <summary>The dates don't cover the track's length: allowed, but worth a second look.</summary>
    public bool ShowSpanWarning => TrackDays > 0 && !HasDateError && SpanDays != TrackDays;

    public string SpanWarningText => ShowSpanWarning
        ? _localizer["FinishedProgramSpanWarningFormat", _localizer.Format("ProgramDays", SpanDays), _localizer.Format("ProgramDays", TrackDays)].Value
        : "";

    public bool CanSave => SelectedProgram is not null && SelectedTrack is not null && !HasDateError && EndDate <= Today;

    private int SpanDays => EndDate.DayNumber - StartDate.DayNumber + 1;

    /// <summary>A cleared picker hands back null: the start fits the track again.</summary>
    public void SetStartDate(DateOnly? date)
    {
        _startPicked = date is not null;
        if (date is { } d)
        {
            StartDate = d;
        }
        else
        {
            FitStart();
        }
    }

    /// <summary>A cleared or future end falls back to today; a start the user hasn't picked follows it.</summary>
    public void SetEndDate(DateOnly? date)
    {
        EndDate = date is { } d && d <= Today ? d : Today;
        if (!_startPicked)
        {
            FitStart();
        }
    }

    public FinishedProgramEntry ToEntry() =>
        CanSave && SelectedProgram is { } program && SelectedTrack is { } track
            ? new(program, track, StartDate, EndDate)
            : throw new InvalidOperationException("The finished program isn't valid yet.");

    partial void OnSelectedProgramChanged(WorkoutProgram? value) => SelectedTrack = value?.Tracks.FirstOrDefault();

    partial void OnSelectedTrackChanged(ProgramTrack? value)
    {
        if (value is not null)
        {
            _startPicked = false;
            FitStart();
        }
    }

    private void FitStart() => StartDate = EndDate.AddDays(1 - Math.Max(TrackDays, 1));
}
