using Microsoft.Extensions.Localization;
using Microsoft.UI.Xaml.Controls;
using ShowUp.Core.Catalog;
using ShowUp.Core.Navigation;
using ShowUp.Core.Services;
using ShowUp.Core.Storage;
using ShowUp.Core.Tracking;
using ShowUp.Services.Dialogs;

namespace ShowUp.Core.Tests.ViewModels;

internal sealed class PassThroughLocalizer : IStringLocalizer
{
    public LocalizedString this[string name] => new(name, name);

    public LocalizedString this[string name, params object[] arguments] => new(name, $"{name}({string.Join(",", arguments)})");

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
}

internal sealed class RecordingNavigationService : INavigationService
{
    public List<(Type ViewModel, object? Parameter)> Navigations { get; } = [];

    public bool CanGoBack => false;

    public NavigationSection? CurrentSection => null;

    public void Initialize() { }

    public void Navigate<TViewModel>() => Navigations.Add((typeof(TViewModel), null));

    public void Navigate<TViewModel>(object? parameter) => Navigations.Add((typeof(TViewModel), parameter));

    public int BackCount { get; private set; }

    public bool GoBack()
    {
        BackCount++;
        return true;
    }

    public void ClearBackStack() { }
}

internal sealed class RecordingSectionNavigator : ISectionNavigator
{
    public List<NavigationSection> Sections { get; } = [];

    public void NavigateToSection(NavigationSection section) => Sections.Add(section);
}

internal sealed class StubConfirmationDialogService : IConfirmationDialogService
{
    public ConfirmationResult Result { get; set; } = ConfirmationResult.Confirmed;

    public List<(string Title, string Text)> Asked { get; } = [];

    public Task<ConfirmationResult> ShowAsync(string title, string text, string confirm, string decline)
    {
        Asked.Add((title, text));
        return Task.FromResult(Result);
    }

    public Task<DialogChoice> ChooseAsync(string title, string text, string primary, string secondary) =>
        throw new NotSupportedException();

    public List<(string Title, string Confirm, string? Cancel)> Destructive { get; } = [];

    public Task<ConfirmationResult> ConfirmDestructiveAsync(string title, string text, string confirm, string? cancel = null)
    {
        Asked.Add((title, text));
        Destructive.Add((title, confirm, cancel));
        return Task.FromResult(Result);
    }
}

/// <summary>Records the write calls; <see cref="All"/> (or <see cref="Active"/> for one) is what the getters return.</summary>
internal sealed class RecordingEnrollmentService : IActiveEnrollmentService
{
    public List<ActiveEnrollment> All { get; set; } = [];

    /// <summary>The single active enrollment: setting it replaces <see cref="All"/>.</summary>
    public ActiveEnrollment? Active
    {
        get => All.FirstOrDefault();
        set => All = value is null ? [] : [value];
    }

    public HashSet<Guid> ReadOnlyIds { get; } = [];

    public Guid? PrimaryId { get; set; }

    public List<string> Calls { get; } = [];

    public Exception? EnrollFailure { get; set; }

    public Exception? EndFailure { get; set; }

    public EnrollmentEndReason? EndReason { get; private set; }

    public Guid? ReplacedId { get; private set; }

    public (WorkoutProgram Program, ProgramTrack Track, DateOnly Start)? Enrolled { get; private set; }

    public Guid? SelectedEnrollmentId { get; private set; }

    public List<ActiveEnrollment> History { get; set; } = [];

    public void Invalidate()
    {
    }

    public Task<IReadOnlyList<ActiveEnrollment>> GetHistoryAsync() => Task.FromResult<IReadOnlyList<ActiveEnrollment>>([.. History]);

    public Task<IReadOnlyList<CompletedSession>> GetHistoryCompletionsAsync(Guid enrollmentId) => Task.FromResult<IReadOnlyList<CompletedSession>>([]);

    public Task<IReadOnlyList<ActiveEnrollment>> GetAllAsync() => Task.FromResult<IReadOnlyList<ActiveEnrollment>>([.. All]);

    public Task<ActiveEnrollment?> GetSelectedAsync() =>
        Task.FromResult(All.FirstOrDefault(e => e.Id == SelectedEnrollmentId) ?? All.FirstOrDefault());

    public Task<ActiveEnrollment?> GetAsync(Guid enrollmentId) => Task.FromResult(All.FirstOrDefault(e => e.Id == enrollmentId));

    public Task SelectAsync(Guid enrollmentId)
    {
        Calls.Add("Select");
        SelectedEnrollmentId = enrollmentId;
        return Task.CompletedTask;
    }

    public Task<ActiveEnrollment?> GetPrimaryAsync() =>
        Task.FromResult(All.FirstOrDefault(e => e.Id == PrimaryId) ?? All.FirstOrDefault());

    public Task<bool> HasPrimaryChoiceAsync() => Task.FromResult(All.Any(e => e.Id == PrimaryId));

    public Task SetPrimaryAsync(Guid enrollmentId)
    {
        PrimaryId = enrollmentId;
        return Task.CompletedTask;
    }

    public bool IsReadOnly(ActiveEnrollment enrollment) => ReadOnlyIds.Contains(enrollment.Id);

    public TrackingMode? EnrolledMode { get; private set; }

    public List<(Guid Enrollment, TrackingMode Mode)> ModeChanges { get; } = [];

    public Task SetModeAsync(Guid enrollmentId, TrackingMode mode)
    {
        ModeChanges.Add((enrollmentId, mode));
        return Task.CompletedTask;
    }

    public bool? EnrolledStrikes { get; private set; }

    public List<(Guid Enrollment, bool On)> StrikeChanges { get; } = [];

    public Exception? StrikesFailure { get; set; }

    public Task SetStrikesAsync(Guid enrollmentId, bool on)
    {
        if (StrikesFailure is not null)
        {
            return Task.FromException(StrikesFailure);
        }

        StrikeChanges.Add((enrollmentId, on));
        return Task.CompletedTask;
    }

    /// <summary>What the next <see cref="StrikeOutAsync"/> ends.</summary>
    public List<Guid> StrikeOuts { get; } = [];

    private int _strikeOutCalls;

    public int StrikeOutCalls => Volatile.Read(ref _strikeOutCalls);

    public Exception? StrikeOutFailure { get; set; }

    public Task<IReadOnlyList<Guid>> StrikeOutAsync()
    {
        Interlocked.Increment(ref _strikeOutCalls);
        if (StrikeOutFailure is not null)
        {
            return Task.FromException<IReadOnlyList<Guid>>(StrikeOutFailure);
        }

        List<Guid> ended = [.. StrikeOuts];
        StrikeOuts.Clear();
        All.RemoveAll(e => ended.Contains(e.Id));
        return Task.FromResult<IReadOnlyList<Guid>>(ended);
    }

    /// <summary>What <see cref="StrikesAfterUncrossAsync"/> answers for any session.</summary>
    public int StrikesAfterUncross { get; set; }

    public Task<int> StrikesAfterUncrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex) => Task.FromResult(StrikesAfterUncross);

    /// <summary>Handed out once by <see cref="TakeStruckOutAsync"/>.</summary>
    public StruckOutProgram? StruckOut { get; set; }

    public Task<StruckOutProgram?> GetStruckOutAsync() => Task.FromResult(StruckOut);

    public List<(Guid Enrollment, bool StartedAgain)> StruckOutMarks { get; } = [];

    public Task MarkStruckOutShownAsync(Guid failedEnrollmentId, bool startedAgain)
    {
        StruckOutMarks.Add((failedEnrollmentId, startedAgain));
        StruckOut = null;
        return Task.CompletedTask;
    }

    public List<Guid> StartedAgain { get; } = [];

    public Task<ActiveEnrollment> StartAgainAsync(Guid failedEnrollmentId)
    {
        Calls.Add("StartAgain");
        StartedAgain.Add(failedEnrollmentId);
        var failed = History.First(e => e.Id == failedEnrollmentId);
        ActiveEnrollment restarted = new(new EnrollmentEntity { Id = Guid.NewGuid() }, failed.Program, failed.Track, failed.Calendar);
        All.Add(restarted);
        SelectedEnrollmentId = restarted.Id;
        return Task.FromResult(restarted);
    }

    public Task<ActiveEnrollment> EnrollAsync(
        WorkoutProgram program, ProgramTrack track, DateOnly startDate, TrackingMode mode = TrackingMode.Lenient, bool strikes = false)
    {
        if (EnrollFailure is not null)
        {
            return Task.FromException<ActiveEnrollment>(EnrollFailure);
        }

        Calls.Add("Enroll");
        Enrolled = (program, track, startDate);
        EnrolledMode = mode;
        EnrolledStrikes = strikes;
        return Task.FromResult(new ActiveEnrollment(new EnrollmentEntity { Id = Guid.NewGuid() }, program, track, new EnrollmentCalendar(startDate, 1, [])));
    }

    public Task<ActiveEnrollment> ReplaceAsync(
        Guid enrollmentId,
        EnrollmentEndReason reason,
        WorkoutProgram program,
        ProgramTrack track,
        DateOnly startDate,
        TrackingMode mode = TrackingMode.Lenient,
        bool strikes = false)
    {
        if (EndFailure is not null)
        {
            return Task.FromException<ActiveEnrollment>(EndFailure);
        }

        if (EnrollFailure is not null)
        {
            return Task.FromException<ActiveEnrollment>(EnrollFailure);
        }

        Calls.Add($"Replace:{reason}");
        EndReason = reason;
        ReplacedId = enrollmentId;
        Enrolled = (program, track, startDate);
        EnrolledMode = mode;
        EnrolledStrikes = strikes;
        All.RemoveAll(e => e.Id == enrollmentId);
        return Task.FromResult(new ActiveEnrollment(new EnrollmentEntity { Id = Guid.NewGuid() }, program, track, new EnrollmentCalendar(startDate, 1, [])));
    }

    public Task EndAsync(Guid enrollmentId, EnrollmentEndReason reason)
    {
        if (EndFailure is not null)
        {
            return Task.FromException(EndFailure);
        }

        Calls.Add($"End:{reason}");
        EndReason = reason;
        All.RemoveAll(e => e.Id == enrollmentId);
        return Task.CompletedTask;
    }

    public List<CompletedSession> Completions { get; set; } = [];

    public Task<IReadOnlyList<CompletedSession>> GetCompletionsAsync(Guid enrollmentId) => Task.FromResult<IReadOnlyList<CompletedSession>>([.. Completions]);

    public Task<IReadOnlyList<BonusWorkoutEntity>> GetBonusWorkoutsAsync(Guid enrollmentId) => Task.FromResult<IReadOnlyList<BonusWorkoutEntity>>([]);

    public List<(int Day, int Session, string? Ink, Guid? CompletionId)> Crosses { get; } = [];

    public List<Guid> CrossedEnrollments { get; } = [];

    public Task CrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex, string? inkJson = null, Guid? completionId = null)
    {
        CrossedEnrollments.Add(enrollmentId);
        Crosses.Add((dayIndex, sessionIndex, inkJson, completionId));
        return Task.CompletedTask;
    }

    public Task<bool> FinishAsync(Guid enrollmentId)
    {
        Calls.Add("Finish");
        return Task.FromResult(FinishResult);
    }

    public bool FinishResult { get; set; } = true;

    public Task UncrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex) => Task.CompletedTask;

    public Task ShiftAsync(Guid enrollmentId, DateOnly fromDate, int days) => Task.CompletedTask;

    public Task RemoveLatestShiftAsync(Guid enrollmentId, ScheduleShift shift) => Task.CompletedTask;

    public Task<BreakOffer?> GetBreakOfferAsync() => Task.FromResult<BreakOffer?>(null);

    public Task<BreakUndo> TakeBreakAsync(DateOnly from, DateOnly? until) => Task.FromResult(new BreakUndo(new Dictionary<string, string>(), 0));

    public Task<BreakOffer?> GetStruckOutBreakOfferAsync(Guid failedEnrollmentId) => Task.FromResult<BreakOffer?>(null);

    public Task KeepStruckOutAsync(Guid failedEnrollmentId, DateOnly from, DateOnly? until) => Task.CompletedTask;

    public Task EndBreakAsync() => Task.CompletedTask;

    public Task UndoBreakAsync(BreakUndo undo) => Task.CompletedTask;

    public Task<bool> CanUndoBreakAsync(BreakUndo undo) => Task.FromResult(false);

    public Task RemoveFromHistoryAsync(Guid enrollmentId) => Task.CompletedTask;

    public Exception? CatchUpFailure { get; set; }

    public List<(Guid Enrollment, int Days)> CatchUps { get; } = [];

    public Task CatchUpAsync(Guid enrollmentId, int days)
    {
        if (CatchUpFailure is not null)
        {
            return Task.FromException(CatchUpFailure);
        }

        Calls.Add($"CatchUp:{days}");
        CatchUps.Add((enrollmentId, days));
        return Task.CompletedTask;
    }

    public Exception? AddFinishedFailure { get; set; }

    public List<(WorkoutProgram Program, ProgramTrack Track, DateOnly Start, DateOnly End)> Finished { get; } = [];

    public Task<Guid> AddFinishedAsync(WorkoutProgram program, ProgramTrack track, DateOnly startDate, DateOnly endDate)
    {
        if (AddFinishedFailure is not null)
        {
            return Task.FromException<Guid>(AddFinishedFailure);
        }

        Finished.Add((program, track, startDate, endDate));
        return Task.FromResult(Guid.NewGuid());
    }

    public Task<IReadOnlyList<BonusWorkoutEntity>> GetBonusWorkoutsAsync(DateOnly from, DateOnly to) => Task.FromResult<IReadOnlyList<BonusWorkoutEntity>>([]);

    public Task<BonusWorkoutEntity> LogBonusAsync(string? workoutId, string title, DateOnly date, int? durationMinutes) =>
        Task.FromResult(new BonusWorkoutEntity { WorkoutId = workoutId, Title = title, Date = date, DurationMinutes = durationMinutes });

    public Task RemoveBonusAsync(Guid id) => Task.CompletedTask;
}

internal sealed class RecordingDialogService : IDialogService
{
    public List<(string Title, string Content)> Shown { get; } = [];

    public Task<ContentDialogResult> ShowAsync(string title, string content)
    {
        Shown.Add((title, content));
        return Task.FromResult(ContentDialogResult.Primary);
    }

    public Task<ContentDialogResult> ShowAsync(ContentDialog contentDialog) => Task.FromResult(ContentDialogResult.Primary);
}

internal sealed class RecordingCatchUpPrompt : ICatchUpPrompt
{
    public List<(string Program, int PastDays)> Asked { get; } = [];

    /// <summary>Days to mark (0 leaves them empty, the default); null cancels.</summary>
    public int? Result { get; set; } = 0;

    public Task<int?> AskAsync(string programName, int pastDays)
    {
        Asked.Add((programName, pastDays));
        return Task.FromResult(Result);
    }
}

internal sealed class StubFinishedProgramDialog : IFinishedProgramDialog
{
    public int Shown { get; private set; }

    /// <summary>What the user entered; null cancels.</summary>
    public FinishedProgramEntry? Result { get; set; }

    public Task<FinishedProgramEntry?> ShowAsync()
    {
        Shown++;
        return Task.FromResult(Result);
    }
}
