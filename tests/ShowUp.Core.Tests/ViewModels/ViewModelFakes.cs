using Microsoft.Extensions.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ShowUp.Core.Marking;
using ShowUp.Core.Navigation;
using ShowUp.Core.Services;
using ShowUp.Core.Storage;
using ShowUp.Core.Tracking;
using ShowUp.Services.Dialogs;
using ShowUp.Services.Settings;

namespace ShowUp.Core.Tests.ViewModels;

internal sealed class FakeStringLocalizer : IStringLocalizer
{
    public LocalizedString this[string name] => new(name, name, resourceNotFound: true);

    public LocalizedString this[string name, params object[] arguments] => new(name, $"{name}({string.Join(",", arguments)})", resourceNotFound: true);

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
}

internal sealed class FakeCrossMoment : ICrossMoment
{
    public List<CrossMomentInfo> Shown { get; } = [];

    public CrossMomentResult DrawResult { get; set; } = CrossMomentResult.Auto;

    public List<CrossMomentDrawRequest> DrawRequests { get; } = [];

    /// <summary>How many more times "I was sick or away" is pressed.</summary>
    public int Excuses { get; set; }

    /// <summary>When set, a shown moment stays up until it completes (the user dismisses it).</summary>
    public TaskCompletionSource? Hold { get; set; }

    public Task ShowAsync(CrossMomentInfo info)
    {
        Shown.Add(info);
        if (Excuses-- > 0)
        {
            info.Excuse?.Invoke();
        }

        return Hold?.Task ?? Task.CompletedTask;
    }

    /// <summary>Runs while the user is "drawing", e.g. to let the clock pass a cut-off.</summary>
    public Action? WhileDrawing { get; set; }

    public Task<CrossMomentResult> DrawAsync(CrossMomentDrawRequest request)
    {
        DrawRequests.Add(request);
        WhileDrawing?.Invoke();
        return Task.FromResult(DrawResult);
    }
}

internal sealed class FakeMarkingFeedback : IMarkingFeedback
{
    public bool SoundEnabled { get; set; }

    public bool HapticsEnabled { get; set; }

    public void StrokeDrawn() { }

    public void SessionTicked() { }

    public void CrossLanded() { }

    public void ScratchStart() { }

    public void ScratchSpeed(double normalizedSpeed) { }

    public void ScratchStop() { }

    public void DayTaken() { }
}

internal sealed class FakeConfirmationDialogService : IConfirmationDialogService
{
    public ConfirmationResult Result { get; set; } = ConfirmationResult.Confirmed;

    public List<string> Messages { get; } = [];

    public IEnumerable<(string Confirm, string? Cancel)> Buttons => Destructive.Select(q => (q.Confirm, q.Cancel));

    public Task<ConfirmationResult> ShowAsync(string title, string text, string confirm, string decline)
    {
        Messages.Add(text);
        return Task.FromResult(Result);
    }

    public DialogChoice Choice { get; set; } = DialogChoice.Secondary;

    public Task<DialogChoice> ChooseAsync(string title, string text, string primary, string secondary) => Task.FromResult(Choice);

    public List<(string Title, string Text, string Confirm, string? Cancel)> Destructive { get; } = [];

    /// <summary>Runs while the destructive question is up.</summary>
    public Func<Task>? WhileAsking { get; set; }

    public async Task<ConfirmationResult> ConfirmDestructiveAsync(string title, string text, string confirm, string? cancel = null)
    {
        Messages.Add(text);
        Destructive.Add((title, text, confirm, cancel));
        if (WhileAsking is not null)
        {
            await WhileAsking();
        }

        return Result;
    }
}

internal sealed class FakeBonusWorkoutDialog : IBonusWorkoutDialog
{
    public string? Title { get; set; }

    public string? WorkoutId { get; set; }

    /// <summary>The day picked in the dialog; the suggested one when null.</summary>
    public DateOnly? Date { get; set; }

    public Task<BonusWorkoutEntry?> ShowAsync(DateOnly date) =>
        Task.FromResult<BonusWorkoutEntry?>(Title is null ? null : new(WorkoutId, Title, null, Date ?? date));
}

internal sealed class FakeSectionNavigator : ISectionNavigator
{
    public List<NavigationSection> Sections { get; } = [];

    public void NavigateToSection(NavigationSection section) => Sections.Add(section);
}

internal sealed class FakeAppPreferences : IAppPreferences
{
    public int DataVersion { get; set; }

    public ShowUp.Core.Tracking.CalendarViewMode CalendarViewMode { get; set; }

    public bool FirstStart { get; set; }

    public int LaunchCount { get; set; }

    public bool OfferUserRating { get; set; }

    public ElementTheme Theme { get; set; }

    public bool MarkerSoundEnabled { get; set; }

    public bool MarkerHapticsEnabled { get; set; }

    public CrossMomentMode CrossMomentMode { get; set; }

    public CrossOffStyle CrossOffStyle { get; set; }

    public MarkerColor MarkerColor { get; set; }

    public PenThickness PenThickness { get; set; } = PenThickness.Medium;

    public UnitSystem UnitSystem { get; set; }

    public bool LastKnownPro { get; set; }


    public void UseProAccount(string? userId)

    {

    }

    public DateTimeOffset? LastKnownProExpires { get; set; }

    public Guid? SelectedEnrollmentId { get; set; }
}

internal sealed class RecordingJournalDialogs : IJournalDialogs
{
    public List<string> Calls { get; } = [];

    public Task ShowDayAsync(Guid enrollmentId, int dayIndex) => Record($"day:{dayIndex}");

    public Task LogResultsAsync(Guid enrollmentId, int dayIndex, int sessionIndex) => Record($"results:{dayIndex}:{sessionIndex}");

    public Task LogBonusResultsAsync(BonusWorkoutEntity bonus) => Record($"bonus:{bonus.WorkoutId}");

    public Task EditProgramNoteAsync(Guid enrollmentId) => Record("program-note");

    private Task Record(string call)
    {
        Calls.Add(call);
        return Task.CompletedTask;
    }
}

/// <summary>A journal with no notes or results; a session has metrics only when <see cref="HasMetrics"/> says so.</summary>
internal sealed class StubJournalService : IJournalService
{
    public Func<int, int, bool> HasMetrics { get; set; } = (_, _) => false;

    public Task<string> GetProgramNoteAsync(Guid enrollmentId) => Task.FromResult("");

    public Task SaveProgramNoteAsync(Guid enrollmentId, string? text) => Task.CompletedTask;

    public Task<DayJournal?> GetDayAsync(Guid enrollmentId, int dayIndex) => Task.FromResult<DayJournal?>(null);

    public Task SaveDayAsync(Guid enrollmentId, int dayIndex, DayEdit edit) => Task.CompletedTask;

    public Task<bool> HasMetricsAsync(Guid enrollmentId, int dayIndex, int sessionIndex) => Task.FromResult(HasMetrics(dayIndex, sessionIndex));

    public Task<ResultsSheet?> GetResultsSheetAsync(Guid enrollmentId, int dayIndex, int sessionIndex) => Task.FromResult<ResultsSheet?>(null);

    public Task<ResultsSheet?> GetBonusResultsSheetAsync(BonusWorkoutEntity bonus) => Task.FromResult<ResultsSheet?>(null);

    public Task SaveResultsAsync(MetricTarget target, IReadOnlyDictionary<string, MetricValue> values) => Task.CompletedTask;

    public IReadOnlyList<HeadlineResult> Headlines { get; set; } = [];

    public Task<IReadOnlyList<HeadlineResult>> GetHeadlineResultsAsync(Guid enrollmentId) => Task.FromResult(Headlines);

    public IReadOnlyList<ResultsTable> Results { get; set; } = [];

    /// <summary>When set, loads wait for it; <see cref="MaxConcurrentLoads"/> shows whether they overlapped.</summary>
    public TaskCompletionSource? ResultsGate { get; set; }

    public int ResultsCalls { get; private set; }

    public int MaxConcurrentLoads { get; private set; }

    private int _loading;

    public async Task<IReadOnlyList<ResultsTable>> GetResultsAsync(Guid enrollmentId)
    {
        ResultsCalls++;
        MaxConcurrentLoads = Math.Max(MaxConcurrentLoads, ++_loading);
        try
        {
            if (ResultsGate is { } gate)
            {
                await gate.Task;
            }

            return Results;
        }
        finally
        {
            _loading--;
        }
    }
}
