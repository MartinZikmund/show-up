using Microsoft.Extensions.Logging;
using ShowUp.Core.Browsing;
using ShowUp.Core.Catalog;
using ShowUp.Core.CustomPrograms;
using ShowUp.Core.Entitlements;
using ShowUp.Core.Localization;
using ShowUp.Core.Services;

namespace ShowUp.Core.ViewModels;

/// <summary>The catalog as a filterable, sortable grid of program cards, under the user's own schedules.</summary>
public partial class ProgramsViewModel : ViewModelBase
{
    private readonly IStringLocalizer _localizer;
    private readonly ICatalogService _catalog;
    private readonly ICustomProgramService _customPrograms;
    private readonly IEntitlementService _entitlements;
    private readonly INavigationService _navigation;
    private readonly ILogger<ProgramsViewModel> _logger;
    private IReadOnlyList<ProgramCardViewModel> _all = [];
    private SynchronizationContext? _context;
    private bool _listening;

    public ProgramsViewModel(
        IStringLocalizer localizer,
        ICatalogService catalog,
        ICustomProgramService customPrograms,
        IEntitlementService entitlements,
        INavigationService navigation,
        CatalogBrowseState browseState,
        ILogger<ProgramsViewModel> logger)
    {
        _localizer = localizer;
        _catalog = catalog;
        _customPrograms = customPrograms;
        _entitlements = entitlements;
        _navigation = navigation;
        _logger = logger;
        CanCreateSchedule = customPrograms.CanEdit;
        PageTitle = localizer["Programs"];
        Filters = new(localizer, browseState);
        Filters.Changed += (_, _) => ShowMatches();
    }

    [ObservableProperty]
    public partial IReadOnlyList<ProgramCardViewModel> Programs { get; private set; } = [];

    public CatalogFiltersViewModel Filters { get; }

    [ObservableProperty]
    public partial bool HasNoMatches { get; private set; }

    /// <summary>The user's own programs, oldest first; still listed (read-only) after a lapse.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCustomPrograms))]
    public partial IReadOnlyList<ProgramCardViewModel> CustomPrograms { get; private set; } = [];

    public bool HasCustomPrograms => CustomPrograms.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowScheduleGate))]
    [NotifyCanExecuteChangedFor(nameof(NewScheduleCommand))]
    public partial bool CanCreateSchedule { get; private set; }

    public bool ShowScheduleGate => !CanCreateSchedule;

    public override void ViewLoaded()
    {
        base.ViewLoaded();
        if (!_listening)
        {
            _listening = true;
            _context = SynchronizationContext.Current;
            _entitlements.Changed += OnEntitlementsChanged;
        }

        RunInBackground();
    }

    public override void ViewUnloaded()
    {
        base.ViewUnloaded();
        if (_listening)
        {
            _listening = false;
            _entitlements.Changed -= OnEntitlementsChanged;
        }
    }

    public async Task LoadAsync()
    {
        if (_all.Count > 0)
        {
            return;
        }

        var catalog = await _catalog.GetCatalogAsync();
        var workouts = catalog.WorkoutsById;
        _all = catalog.Programs.Where(p => !p.IsCustom).Select(p => ToCard(p, 0, workouts)).ToList();
        List<ProgramCardViewModel> custom = [];
        foreach (var program in catalog.Programs.Where(p => p.IsCustom))
        {
            custom.Add(ToCard(program, await _customPrograms.GetVersionNumberAsync(program.Id, program.Revision), workouts));
        }

        CustomPrograms = custom;

        Filters.SetCatalog(_all);
        ShowMatches();
    }

    [RelayCommand]
    private void Open(ProgramCardViewModel? card)
    {
        if (card is not null)
        {
            _navigation.Navigate<ProgramDetailViewModel>(card.Id);
        }
    }

    [RelayCommand(CanExecute = nameof(CanCreateSchedule))]
    private void NewSchedule() => _navigation.Navigate<ScheduleBuilderViewModel>(null);

    [RelayCommand]
    private void OpenPro() => _navigation.Navigate<ProViewModel>();

    private void ShowMatches()
    {
        if (_all.Count > 0)
        {
            Programs = Filters.Apply();
            HasNoMatches = Programs.Count == 0;
        }
    }

    private ProgramCardViewModel ToCard(WorkoutProgram program, int versionNumber, IReadOnlyDictionary<string, Workout> workouts)
    {
        bool official = program.Verification == VerificationLevel.Official;
        var days = program.Tracks.Select(_catalog.GetTrackDays).OrderByDescending(d => d.Count).FirstOrDefault() ?? [];
        int? minutes = ProgramFacts.AverageMinutes(days, workouts);
        string second = program.IsCustom
            ? _localizer.Format("ProgramWeeks", program.Tracks.FirstOrDefault()?.Phases.Sum(p => p.Weeks.Count) ?? 0)
            : _localizer.Format("ProgramTracks", program.Tracks.Count);

        string daysText = _localizer.Format("ProgramDays", days.Count);
        string publisher = program.IsCustom ? _localizer["CustomProgramFamily"].Value : program.Publisher ?? "";
        string summary = _localizer["ProgramCardSummaryFormat", daysText, second].Value;
        string intensity = program.Intensity is { } level ? _localizer[$"Intensity{level}"].Value : "";
        string verification = program.IsCustom ? _localizer["CustomProgramBadgeFormat", versionNumber].Value : _localizer[official ? "VerificationOfficial" : "VerificationCommunity"].Value;
        string[] spoken =
        [
            program.Name,
            publisher,
            summary,
            minutes is null ? _localizer["ProgramLengthVaries"].Value : _localizer["ProgramAverageFormat", minutes].Value,
            intensity.Length == 0 ? "" : _localizer["IntensityFormat", intensity].Value,
            verification,
        ];

        return new ProgramCardViewModel(
            program.Id,
            program.Name,
            program.IsCustom ? publisher : program.Family,
            publisher,
            days.Count,
            program.Tracks.Count,
            program.AccentColor,
            ProgramPhotos.For(program, workouts),
            program.Verification,
            daysText,
            minutes is null ? _localizer["ProgramLengthVaries"].Value : _localizer["ProgramMinutesFormat", minutes].Value,
            (int)(program.Intensity ?? 0),
            intensity,
            summary,
            verification,
            program.IsCustom ? _localizer["CustomProgramBadgeTooltip"] : _localizer[official ? "VerificationOfficialTooltip" : "VerificationCommunityTooltip"],
            string.Join(", ", spoken.Where(s => s.Length > 0)),
            ProgramFacts.Type(days, workouts),
            minutes);
    }

    private void OnEntitlementsChanged(object? sender, EventArgs e)
    {
        if (_context is null || _context == SynchronizationContext.Current)
        {
            CanCreateSchedule = _customPrograms.CanEdit;
        }
        else
        {
            _context.Post(_ => CanCreateSchedule = _customPrograms.CanEdit, null);
        }
    }

    private async void RunInBackground()
    {
        try
        {
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Loading the program catalog failed.");
        }
    }
}
