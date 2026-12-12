using System.Globalization;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using ShowUp.Core.Achievements;
using ShowUp.Core.Messages;
using ShowUp.Core.Services;

namespace ShowUp.Core.ViewModels;

/// <param name="StatusText">"Earned 3 Nov" or "Locked": text, so the state never rests on dimming alone.</param>
/// <param name="AutomationName">One sentence for a screen reader: title, state, and how to earn it.</param>
public sealed partial record AchievementItemViewModel(
    AchievementId Id,
    string Glyph,
    string Title,
    string Description,
    bool IsEarned,
    string StatusText,
    string AutomationName)
{
    public string AutomationId => $"Achievement_{Id}";

    /// <summary>Locked badges are dimmed.</summary>
    public double Opacity => IsEarned ? 1 : 0.5;
}

/// <summary>The badge grid: what has been earned and when, and how to earn the rest.</summary>
public partial class AchievementsViewModel : ViewModelBase
{
    private readonly IAchievementService _achievements;
    private readonly INavigationService _navigation;
    private readonly IMessenger _messenger;
    private readonly IStringLocalizer _localizer;
    private readonly LiveRefresher _live;
    private readonly SemaphoreSlim _loadGate = new(1, 1);

    public AchievementsViewModel(
        IAchievementService achievements,
        INavigationService navigation,
        IMessenger messenger,
        IStringLocalizer localizer,
        TimeProvider time,
        ILogger<AchievementsViewModel> logger)
    {
        _achievements = achievements;
        _navigation = navigation;
        _messenger = messenger;
        _localizer = localizer;
        _live = new(time, logger, "Loading the achievements failed.", LoadAsync, _ => TimeSpan.FromDays(1));
        PageTitle = localizer["Achievements"];
    }

    [ObservableProperty]
    public partial IReadOnlyList<AchievementItemViewModel> Items { get; private set; } = [];

    [ObservableProperty]
    public partial string SummaryText { get; private set; } = "";

    public override void ViewLoaded()
    {
        base.ViewLoaded();
        _live.RunInBackground(StartAsync);
    }

    public override void ViewUnloaded()
    {
        base.ViewUnloaded();
        _live.Deactivate();
        _messenger.UnregisterAll(this);
    }

    private async Task StartAsync()
    {
        if (_live.Activate())
        {
            _messenger.Register<AchievementsViewModel, TrackingChangedMessage>(this, static (r, _) => r._live.OnTrackingChanged());
            _messenger.Register<AchievementsViewModel, DataChangedMessage>(this, static (r, _) => r._live.OnDataChanged());
        }

        await LoadAsync();
    }

    public async Task LoadAsync()
    {
        await _loadGate.WaitAsync();
        try
        {
            Show(await _achievements.GetAsync());
        }
        finally
        {
            _loadGate.Release();
        }
    }

    [RelayCommand]
    private void GoBack() => _navigation.GoBack();

    private void Show(IReadOnlyList<AchievementState> states)
    {
        var culture = CultureInfo.CurrentCulture;
        Items =
        [
            .. states.Select(s =>
            {
                var title = _localizer[s.Definition.TitleKey].Value;
                var description = _localizer[s.Definition.DescriptionKey].Value;
                var status = s.EarnedOn is { } on
                    ? _localizer["AchievementEarnedOn", on.ToString("d", culture)].Value
                    : _localizer["AchievementLocked"].Value;
                return new AchievementItemViewModel(
                    s.Definition.Id,
                    s.Definition.Glyph,
                    title,
                    description,
                    s.IsEarned,
                    status,
                    _localizer["AchievementAutomationName", title, status, description].Value);
            }),
        ];
        SummaryText = _localizer["AchievementsSummary", states.Count(s => s.IsEarned), states.Count].Value;
    }
}
