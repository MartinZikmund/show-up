using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using ShowUp.Core.Catalog;
using ShowUp.Core.CustomPrograms;
using ShowUp.Core.Entitlements;
using ShowUp.Core.Localization;
using ShowUp.Core.Messages;
using ShowUp.Core.Navigation;
using ShowUp.Core.Services;
using ShowUp.Core.Storage;
using ShowUp.Core.Tracking;
using ShowUp.Services;
using ShowUp.Services.Dialogs;

namespace ShowUp.Core.ViewModels;

public sealed record DayPreview(string DayLabel, string Text, bool IsRest);

/// <summary>One "Get the program" button: a localized label and an https address.</summary>
public sealed record ProgramLinkItem(string Label, Uri Uri);

public sealed record WeekPreview(string Label, string PhaseName, IReadOnlyList<DayPreview> Days);

/// <summary>One program: pick a track and a start date, then start it (alongside the others with Pro).</summary>
public partial class ProgramDetailViewModel : ViewModelBase
{
    private const string IssueUrl = "https://github.com/MartinZikmund/show-up/issues/new";
    private const int MaxDaysAhead = 365;

    private readonly IStringLocalizer _localizer;
    private readonly ICatalogService _catalog;
    private readonly IActiveEnrollmentService _enrollments;
    private readonly IConfirmationDialogService _confirmation;
    private readonly ISectionNavigator _navigator;
    private readonly INavigationService _navigation;
    private readonly IDialogService _dialogs;
    private readonly TimeProvider _time;
    private readonly IJournalDialogs _journalDialogs;
    private readonly IEntitlementService _entitlements;
    private readonly ICustomProgramService _customPrograms;
    private readonly IMessenger _messenger;
    private readonly ILauncherService _launcher;
    private readonly ICatchUpPrompt _catchUp;
    private string? _programId;
    private SynchronizationContext? _context;
    private readonly ILogger<ProgramDetailViewModel> _logger;
    private IReadOnlyDictionary<string, Workout> _workouts = new Dictionary<string, Workout>();
    private bool _isStarting;
    private ActiveEnrollment? _enrollment;
    private IReadOnlyList<ActiveEnrollment> _all = [];
    private bool _listening;

    public ProgramDetailViewModel(
        IStringLocalizer localizer,
        ICatalogService catalog,
        IActiveEnrollmentService enrollments,
        IConfirmationDialogService confirmation,
        ISectionNavigator navigator,
        INavigationService navigation,
        IDialogService dialogs,
        TimeProvider time,
        IJournalDialogs journalDialogs,
        IEntitlementService entitlements,
        ICustomProgramService customPrograms,
        IMessenger messenger,
        ILauncherService launcher,
        ICatchUpPrompt catchUp,
        ILogger<ProgramDetailViewModel> logger)
    {
        _localizer = localizer;
        _catalog = catalog;
        _enrollments = enrollments;
        _confirmation = confirmation;
        _navigator = navigator;
        _navigation = navigation;
        _dialogs = dialogs;
        _time = time;
        _journalDialogs = journalDialogs;
        _entitlements = entitlements;
        _customPrograms = customPrograms;
        _messenger = messenger;
        _launcher = launcher;
        _catchUp = catchUp;
        _logger = logger;
        StartDate = _time.GetLocalNow();
    }

    [ObservableProperty]
    public partial WorkoutProgram? Program { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<ProgramTrack> Tracks { get; private set; } = [];

    [ObservableProperty]
    public partial ProgramTrack? SelectedTrack { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<WeekPreview> WeekPreviews { get; private set; } = [];

    /// <summary>The date picker's value; clearing it falls back to today.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? StartDate { get; set; }

    /// <summary>Strict or lenient for the program being started (docs/tracking-modes.md).</summary>
    [ObservableProperty]
    public partial TrackingMode SelectedMode { get; set; } = TrackingMode.Lenient;

    /// <summary>Three strikes for the program being started, off by default (docs/three-strikes.md).</summary>
    [ObservableProperty]
    public partial bool SelectedStrikes { get; set; }

    [ObservableProperty]
    public partial bool IsNotFound { get; private set; }

    /// <summary>This is the program being tracked, so it has notes and results.</summary>
    [ObservableProperty]
    public partial bool IsActiveProgram { get; private set; }

    /// <summary>Free with another program running (starting this one replaces it), or this one is read-only after a lapse.</summary>
    [ObservableProperty]
    public partial bool ShowMultiProgramHint { get; private set; }

    [ObservableProperty]
    public partial string TrackSummary { get; private set; } = "";

    [ObservableProperty]
    public partial string AverageText { get; private set; } = "";

    /// <summary>"Custom · v2" for the user's own programs.</summary>
    [ObservableProperty]
    public partial string VersionText { get; private set; } = "";

    /// <summary>A custom program and Pro: it can be edited, deleted and started.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCustomLockedHint))]
    [NotifyCanExecuteChangedFor(nameof(EditCommand), nameof(StartCommand))]
    public partial bool CanEditCustom { get; private set; }

    public bool IsCustom => Program?.IsCustom == true;

    /// <summary>A custom program after a lapse: visible, but read-only until Pro is back.</summary>
    public bool ShowCustomLockedHint => IsCustom && !CanEditCustom;

    /// <summary>The publisher, shown above the name on the cover.</summary>
    public string CoverCaption => IsCustom ? _localizer["CustomProgramFamily"] : Program?.Publisher ?? "";

    /// <summary>The cover photo, a <see cref="ProgramPhotos"/> key.</summary>
    public string PhotoKey => Program is null ? "" : ProgramPhotos.For(Program, _workouts);

    public int IntensityLevel => (int)(Program?.Intensity ?? 0);

    public string IntensityText => Program?.Intensity is { } intensity ? _localizer[$"Intensity{intensity}"] : "";

    public bool ShowContent => Program is not null;

    public bool ShowTrackSelector => Tracks.Count > 1;

    public bool IsCommunityVerified => Program?.Verification == VerificationLevel.Community;

    public string VerificationGlyph => IsCustom ? "\uE70F" : IsCommunityVerified ? "\uE716" : "\uE930";

    public string VerificationText => IsCustom ? VersionText : _localizer[IsCommunityVerified ? "VerificationCommunity" : "VerificationOfficial"];

    public string VerificationTooltip => _localizer[IsCustom ? "CustomProgramBadgeTooltip" : IsCommunityVerified ? "VerificationCommunityTooltip" : "VerificationOfficialTooltip"];

    /// <summary>Official, stream and buy links the catalog has, each address once; https only.</summary>
    public IReadOnlyList<ProgramLinkItem> Links => IsCustom || Program?.Links is not { } links
        ? []
        : BuildLinks([("ProgramLinkOfficial", links.Official), ("ProgramLinkStream", links.Stream), ("ProgramLinkBuy", links.Buy)]);

    public bool HasLinks => Links.Count > 0;

    public bool ShowIndependenceNotice => !IsCustom && !string.IsNullOrWhiteSpace(Program?.Publisher);

    public string IndependenceNotice => ShowIndependenceNotice
        ? _localizer["ProgramIndependenceNoticeFormat", Program!.Publisher!, Program.Name].Value
        : "";

    private List<ProgramLinkItem> BuildLinks((string LabelKey, string? Url)[] candidates)
    {
        List<ProgramLinkItem> items = [];
        foreach (var (labelKey, url) in candidates)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && items.All(i => i.Uri != uri))
            {
                items.Add(new ProgramLinkItem(_localizer[labelKey].Value, uri));
            }
        }

        return items;
    }

    [RelayCommand]
    private Task OpenLinkAsync(ProgramLinkItem? link) => link is null ? Task.CompletedTask : _launcher.LaunchUriAsync(link.Uri);

    public Uri ReportIssueUri => new($"{IssueUrl}?title={Uri.EscapeDataString($"Calendar issue: {Program?.Name}")}");

    /// <summary>As far back as the track is long, so a program already under way can be caught up (today is at most its last day).</summary>
    public DateTimeOffset MinStartDate => _time.GetLocalNow().AddDays(1 - Math.Max(TrackDayCount, 1));

    private int TrackDayCount => SelectedTrack is { } track ? _catalog.GetTrackDays(track).Count : 0;

    private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    public DateTimeOffset MaxStartDate => _time.GetLocalNow().AddDays(MaxDaysAhead);

    public override void OnNavigatedTo(object? parameter)
    {
        base.OnNavigatedTo(parameter);
        if (!_listening)
        {
            _listening = true;
            _context = SynchronizationContext.Current;
            _entitlements.Changed += OnEntitlementsChanged;

            // A primary chosen after a lapse (or a program started elsewhere) changes the hint.
            _messenger.Register<ProgramDetailViewModel, TrackingChangedMessage>(this, static (r, _) => r.Post(() => r.RunInBackground(r.ReloadEnrollmentsAsync)));
            // Another account (or a sync) may not have this custom program, or runs it differently.
            _messenger.Register<ProgramDetailViewModel, DataChangedMessage>(this, static (r, _) => r.Post(() => r.RunInBackground(r.ReloadAsync)));
        }

        if (parameter is string programId)
        {
            _programId = programId;
            RunInBackground(() => LoadAsync(programId));
        }
    }

    private Task ReloadAsync() => _programId is { } programId ? LoadAsync(programId) : Task.CompletedTask;

    public async Task LoadAsync(string programId)
    {
        IsLoading = true;
        IsNotFound = false;
        try
        {
            var program = await _catalog.GetProgramAsync(programId);
            if (program is null)
            {
                IsNotFound = true;
                return;
            }

            _workouts = (await _catalog.GetCatalogAsync()).WorkoutsById;
            VersionText = program.IsCustom
                ? _localizer["CustomProgramBadgeFormat", await _customPrograms.GetVersionNumberAsync(program.Id, program.Revision)]
                : "";
            _all = await _enrollments.GetAllAsync();
            _enrollment = _all.FirstOrDefault(e => e.Program.Id == program.Id);
            IsActiveProgram = _enrollment is not null;
            UpdateMultiProgramHint();
            Program = program;
            CanEditCustom = program.IsCustom && _customPrograms.CanEdit;
            DeleteCommand.NotifyCanExecuteChanged();
            PageTitle = program.Name;
            SelectedTrack = program.Tracks.FirstOrDefault();
            Tracks = program.Tracks;
            OnPropertyChanged(nameof(ShowContent));
            OnPropertyChanged(nameof(ShowTrackSelector));
            OnPropertyChanged(nameof(IsCommunityVerified));
            OnPropertyChanged(nameof(IsCustom));
            OnPropertyChanged(nameof(ShowCustomLockedHint));
            OnPropertyChanged(nameof(CoverCaption));
            OnPropertyChanged(nameof(PhotoKey));
            OnPropertyChanged(nameof(IntensityLevel));
            OnPropertyChanged(nameof(IntensityText));
            OnPropertyChanged(nameof(VerificationGlyph));
            OnPropertyChanged(nameof(VerificationText));
            OnPropertyChanged(nameof(VerificationTooltip));
            OnPropertyChanged(nameof(ReportIssueUri));
            OnPropertyChanged(nameof(Links));
            OnPropertyChanged(nameof(HasLinks));
            OnPropertyChanged(nameof(ShowIndependenceNotice));
            OnPropertyChanged(nameof(IndependenceNotice));
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void GoBack() => _navigation.GoBack();

    public override void OnNavigatedFrom()
    {
        base.OnNavigatedFrom();
        if (_listening)
        {
            _listening = false;
            _entitlements.Changed -= OnEntitlementsChanged;
            _messenger.UnregisterAll(this);
        }
    }

    /// <summary>Results of this program, without changing which program Calendar shows.</summary>
    [RelayCommand]
    private void OpenResults() => _navigation.Navigate<ProgramResultsViewModel>(_enrollment?.Id);

    [RelayCommand]
    private Task EditProgramNoteAsync() => _enrollment is { } enrollment ? _journalDialogs.EditProgramNoteAsync(enrollment.Id) : Task.CompletedTask;

    [RelayCommand]
    private void OpenPro() => _navigation.Navigate<ProViewModel>();

    private bool CanStart => Program is not null && SelectedTrack is not null && (!IsCustom || CanEditCustom);

    [RelayCommand(CanExecute = nameof(CanEditCustom))]
    private void Edit()
    {
        if (Program is { IsCustom: true } program)
        {
            _navigation.Navigate<ScheduleBuilderViewModel>(program.Id);
        }
    }

    /// <summary>Hides the program after a confirmation, even without Pro; running enrollments keep their pinned revision and history.</summary>
    [RelayCommand(CanExecute = nameof(IsCustom))]
    public async Task DeleteAsync()
    {
        if (Program is not { IsCustom: true } program)
        {
            return;
        }

        var answer = await _confirmation.ConfirmDestructiveAsync(
            _localizer["CustomProgramDeleteTitle"],
            _localizer[IsActiveProgram ? "CustomProgramDeleteRunningMessageFormat" : "CustomProgramDeleteMessageFormat", program.Name],
            _localizer["Delete"]);
        if (answer != ConfirmationResult.Confirmed)
        {
            return;
        }

        try
        {
            await _customPrograms.DeleteAsync(program.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Deleting custom program {ProgramId} failed.", program.Id);
            CanEditCustom = _customPrograms.CanEdit;
            await _dialogs.ShowAsync(_localizer["CustomProgramDeleteFailedTitle"], _localizer["CustomProgramDeleteFailedMessage"]);
            return;
        }

        _navigation.GoBack();
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    public async Task StartAsync()
    {
        if (_isStarting || Program is not { } program || SelectedTrack is not { } track)
        {
            return;
        }

        _isStarting = true;
        try
        {
            // Pro runs programs side by side; restarting one that's running, or Free with one running, replaces it.
            var all = await _enrollments.GetAllAsync();
            var replaced = all.FirstOrDefault(e => e.Program.Id == program.Id)
                ?? (FeatureGate.MaxActivePrograms(_entitlements.IsPro) <= all.Count ? await _enrollments.GetPrimaryAsync() : null);
            if (replaced is not null && _enrollments.IsReadOnly(replaced))
            {
                await _dialogs.ShowAsync(_localizer["ProgramReadOnlyRestartTitle"], _localizer["ProgramReadOnlyRestartMessage"]);
                return;
            }

            if (replaced is not null)
            {
                var answer = await _confirmation.ConfirmDestructiveAsync(
                    _localizer["ProgramReplaceTitle"],
                    _localizer["ProgramReplaceMessageFormat", replaced.Program.Name, program.Name],
                    _localizer["ProgramReplaceConfirm"]);
                if (answer != ConfirmationResult.Confirmed)
                {
                    return;
                }
            }

            var start = ClampedStartDate();
            var mode = SelectedMode;
            int pastDays = Math.Min(Today.DayNumber - start.DayNumber, TrackDayCount);
            int daysToMark = 0;

            // Strict never offers marking days done in bulk.
            if (pastDays > 0 && mode == TrackingMode.Lenient)
            {
                if (await _catchUp.AskAsync(program.Name, pastDays) is not { } answer)
                {
                    return;
                }

                daysToMark = answer;
            }

            ActiveEnrollment started;
            try
            {
                started = replaced is null
                    ? await _enrollments.EnrollAsync(program, track, start, mode, SelectedStrikes)
                    : await _enrollments.ReplaceAsync(replaced.Id, EnrollmentEndReason.Abandoned, program, track, start, mode, SelectedStrikes);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Starting program {ProgramId} failed.", program.Id);
                await _dialogs.ShowAsync(_localizer["ProgramStartFailedTitle"], _localizer["ProgramStartFailedMessage"]);
                return;
            }

            if (daysToMark > 0)
            {
                try
                {
                    await _enrollments.CatchUpAsync(started.Id, daysToMark);
                }
                catch (Exception ex)
                {
                    // The program runs either way; the days can still be crossed by hand.
                    _logger.LogError(ex, "Marking the first {Days} days of {ProgramId} failed.", daysToMark, program.Id);
                    await _dialogs.ShowAsync(_localizer["ProgramCatchUpFailedTitle"], _localizer["ProgramCatchUpFailedMessage"]);
                }
            }

            _navigator.NavigateToSection(NavigationSection.Calendar);
        }
        finally
        {
            _isStarting = false;
        }
    }

    private DateOnly ClampedStartDate()
    {
        DateOnly picked = DateOnly.FromDateTime((StartDate ?? _time.GetLocalNow()).DateTime);
        DateOnly min = DateOnly.FromDateTime(MinStartDate.DateTime);
        DateOnly max = DateOnly.FromDateTime(MaxStartDate.DateTime);
        return picked < min ? min : picked > max ? max : picked;
    }

    private void OnEntitlementsChanged(object? sender, EventArgs e) => Post(() =>
    {
        UpdateMultiProgramHint();
        CanEditCustom = IsCustom && _customPrograms.CanEdit;
    });

    public async Task ReloadEnrollmentsAsync()
    {
        if (Program is not { } program)
        {
            return;
        }

        _all = await _enrollments.GetAllAsync();
        _enrollment = _all.FirstOrDefault(e => e.Program.Id == program.Id);
        IsActiveProgram = _enrollment is not null;
        UpdateMultiProgramHint();
    }

    private void Post(Action action)
    {
        if (_context is null || _context == SynchronizationContext.Current)
        {
            action();
        }
        else
        {
            _context.Post(_ => action(), null);
        }
    }

    private void UpdateMultiProgramHint() =>
        ShowMultiProgramHint = !_entitlements.IsPro
            && _all.Count > 0
            && (_enrollment is null || _enrollments.IsReadOnly(_enrollment));

    partial void OnProgramChanged(WorkoutProgram? value) => StartCommand.NotifyCanExecuteChanged();

    partial void OnSelectedTrackChanged(ProgramTrack? value)
    {
        StartCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(MinStartDate));
        WeekPreviews = value is null ? [] : BuildWeeks(value);
        var days = value is null ? [] : _catalog.GetTrackDays(value);
        AverageText = value is null ? ""
            : ProgramFacts.AverageMinutes(days, _workouts) is { } minutes ? _localizer["ProgramAverageFormat", minutes].Value
            : _localizer["ProgramLengthVaries"].Value;
        TrackSummary = value is null
            ? ""
            : _localizer["ProgramCardSummaryFormat", _localizer.Format("ProgramDays", _catalog.GetTrackDays(value).Count), _localizer.Format("ProgramWeeks", WeekPreviews.Count)].Value;
    }

    partial void OnStartDateChanged(DateTimeOffset? value)
    {
        if (value is null)
        {
            StartDate = _time.GetLocalNow();
        }
    }

    private List<WeekPreview> BuildWeeks(ProgramTrack track)
    {
        List<WeekPreview> weeks = [];
        int dayNumber = 0;
        int weekNumber = 0;
        foreach (ProgramPhase phase in track.Phases)
        {
            foreach (ScheduleWeek week in phase.Weeks)
            {
                weekNumber++;
                List<DayPreview> days = [];
                foreach (ScheduleDay day in week.Days)
                {
                    dayNumber++;
                    days.Add(new DayPreview(
                        _localizer["CalendarDayNumberFormat", dayNumber].Value,
                        string.Join(" + ", day.Sessions.Select(SessionName)),
                        day.IsRestDay(_workouts)));
                }

                string label = _localizer["CalendarWeekFormat", weekNumber].Value;
                bool showsPhase = track.Phases.Count > 1 && !PhaseNaming.RepeatsWeekLabel(phase.Name, label, weekNumber);
                weeks.Add(new WeekPreview(label, showsPhase ? phase.Name : "", days));
            }
        }

        return weeks;
    }

    private string SessionName(ScheduledSession session)
    {
        string name = _workouts.TryGetValue(session.WorkoutId, out var workout) ? workout.Name : session.WorkoutId;
        return session.Optional ? _localizer["ProgramOptionalFormat", name].Value : name;
    }

    private async void RunInBackground(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Loading the program failed.");
        }
    }
}
