using ShowUp.Core.Catalog;
using ShowUp.Core.Storage;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Tracking;

internal static class TestCatalog
{
    public static readonly IReadOnlyList<Workout> Workouts =
    [
        new("run", "Run", 30, WorkoutKind.Cardio, null),
        new("abs", "Abs", 15, WorkoutKind.Abs, null, null, "https://watch.example/abs"),
        new("rest", "Rest", null, WorkoutKind.Rest, null),
        new("fit", "Fit Test", 30, WorkoutKind.FitTest, null, [new("jacks", "Jacks", MetricUnit.Reps), new("time", "Time", MetricUnit.Duration)], "https://watch.example/fit"),
    ];

    /// <summary>One phase; each string is a day, "+" joins its sessions and "?" marks one optional (e.g. "run+abs?").</summary>
    public static WorkoutProgram Program(string id, int revision, params string[] days)
    {
        List<ScheduleWeek> weeks = [];
        foreach (var chunk in days.Chunk(7))
        {
            weeks.Add(new ScheduleWeek([.. chunk.Select(d => new ScheduleDay([.. d.Split('+').Select(w => new ScheduledSession(w.TrimEnd('?'), Optional: w.EndsWith('?')))]))]));
        }

        return new WorkoutProgram(
            id,
            revision,
            $"Program {id} r{revision}",
            "Family",
            "",
            null,
            "#000000",
            VerificationLevel.Official,
            [],
            new DateOnly(2026, 1, 1),
            [new ProgramTrack("t", "Track", [new ProgramPhase("Phase", weeks)])]);
    }

    /// <summary>The program with its own stream link on the first session of a day (first week only).</summary>
    public static WorkoutProgram WithSessionStream(this WorkoutProgram program, int dayIndex, string url)
    {
        var track = program.Tracks[0];
        var phase = track.Phases[0];
        List<ScheduleDay> days = [.. phase.Weeks[0].Days];
        days[dayIndex] = new ScheduleDay([days[dayIndex].Sessions[0] with { StreamUrl = url }, .. days[dayIndex].Sessions.Skip(1)]);
        return program with { Tracks = [track with { Phases = [phase with { Weeks = [new ScheduleWeek(days), .. phase.Weeks.Skip(1)] }] }] };
    }
}

internal sealed class FakeCatalogService(params WorkoutProgram[] programs) : ICatalogService
{
    private readonly WorkoutCatalog _catalog = new(1, [.. TestCatalog.Workouts, .. programs.SelectMany(p => p.Workouts ?? [])], programs);

    public Task<WorkoutCatalog> GetCatalogAsync() => Task.FromResult(_catalog);

    public Task<WorkoutProgram?> GetProgramAsync(string programId, int? revision = null)
    {
        var matches = programs.Where(p => p.Id == programId);
        return Task.FromResult(revision is { } r
            ? matches.FirstOrDefault(p => p.Revision == r)
            : matches.OrderByDescending(p => p.Revision).FirstOrDefault());
    }

    public Task<Workout?> GetWorkoutAsync(string workoutId) =>
        Task.FromResult(_catalog.WorkoutsById.GetValueOrDefault(workoutId));

    public IReadOnlyList<ScheduleDay> GetTrackDays(ProgramTrack track) => track.Days;

    public int Invalidations { get; private set; }

    public void InvalidateCustomPrograms() => Invalidations++;

    public void Invalidate() => Invalidations++;
}

internal sealed class FakeTrackingRepository(TimeProvider time) : ITrackingRepository
{
    private readonly List<EnrollmentEntity> _enrollments = [];
    private readonly List<(Guid Enrollment, CompletedSession Completion)> _completions = [];
    private readonly List<(Guid Enrollment, ScheduleShift Shift)> _shifts = [];
    private readonly List<BonusWorkoutEntity> _bonuses = [];

    public List<(int Day, int Session, DateOnly Date, string? Ink)> Crosses { get; } = [];

    public List<(Guid Enrollment, int Day, int Session)> CrossesByEnrollment { get; } = [];

    public List<(DateOnly From, int Days, int DayCount)> ShiftCalls { get; } = [];

    /// <summary>Shifts throw like the real repository does when every remaining day is crossed.</summary>
    public bool FailShifts { get; set; }

    /// <summary>When set, crosses wait for it, so a test can tap again while a write is in flight.</summary>
    public TaskCompletionSource? CrossGate { get; set; }

    public TimeProvider Time => time;

    private DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    /// <summary>The next enroll or replace throws, the way a failing insert does.</summary>
    public bool FailEnroll { get; set; }

    public async Task<EnrollmentEntity> ReplaceEnrollmentAsync(
        Guid endEnrollmentId,
        EnrollmentEndReason reason,
        string programId,
        int revision,
        string trackId,
        DateOnly startDate,
        TrackingMode mode = TrackingMode.Lenient,
        bool strikes = false)
    {
        var created = await EnrollAsync(programId, revision, trackId, startDate, mode, strikes);
        await EndEnrollmentAsync(endEnrollmentId, reason);
        return created;
    }

    public async Task<EnrollmentEntity> RestartEnrollmentAsync(
        Guid failedEnrollmentId, string programId, int revision, string trackId, DateOnly startDate, TrackingMode mode)
    {
        var id = EnrollmentIds.RestartOf(failedEnrollmentId);
        if (_enrollments.FirstOrDefault(e => e.Id == id) is { } existing)
        {
            return existing;
        }

        var created = await EnrollAsync(programId, revision, trackId, startDate, mode, strikes: true);
        created.Id = id;
        return created;
    }

    public Task<bool> FailEnrollmentAsync(Guid enrollmentId, IReadOnlyList<int> strikeDays)
    {
        if (_enrollments.FirstOrDefault(e => e.Id == enrollmentId && e.EndedAt is null && e.HasStrikes) is not { } row)
        {
            return Task.FromResult(false);
        }

        row.EndedAt = time.GetUtcNow();
        row.EndReason = EnrollmentEndReason.Failed;
        row.StrikesAtEnd = StrikeState.FormatCarried(strikeDays);
        return Task.FromResult(true);
    }

    public Task SetStrikesPausedAsync(Guid enrollmentId, bool paused, IReadOnlyList<int> carried)
    {
        if (_enrollments.FirstOrDefault(e => e.Id == enrollmentId && e.EndedAt is null && e.HasStrikes) is not { } row)
        {
            return Task.CompletedTask;
        }

        if (paused && row.StrikesPausedOn is null)
        {
            row.StrikesPausedOn = Today;
            row.StrikesCarried = StrikeState.FormatCarried([.. StrikeState.ParseCarried(row.StrikesCarried), .. carried]);
        }
        else if (!paused && row.StrikesPausedOn is not null)
        {
            row.StrikesPausedOn = null;
            row.StrikesSince = Today;
        }

        return Task.CompletedTask;
    }

    /// <summary>Where <see cref="ReopenFailedAsync"/> stores its settings; <see cref="TestEnrollments.Create"/> sets it.</summary>
    public ISyncedSettings? Settings { get; set; }

    public async Task<bool> ReopenFailedAsync(Guid enrollmentId, IReadOnlyList<int> carried, IReadOnlyDictionary<string, string>? settings = null)
    {
        if (_enrollments.FirstOrDefault(e => e.Id == enrollmentId && e.EndReason == EnrollmentEndReason.Failed) is not { } row)
        {
            return false;
        }

        row.EndedAt = null;
        row.EndReason = null;
        row.StrikesAtEnd = null;
        row.StrikesCarried = StrikeState.FormatCarried([.. StrikeState.ParseCarried(row.StrikesCarried), .. carried]);
        row.StrikesSince = Today;
        row.StrikesPausedOn = null;
        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
        {
            await Settings!.SetAsync(key, value);
        }

        return true;
    }

    public Task SetStrikesAsync(Guid enrollmentId, bool on, IReadOnlyList<int>? carried = null)
    {
        var row = _enrollments.FirstOrDefault(e => e.Id == enrollmentId && e.EndedAt is null)
            ?? throw new InvalidOperationException("Not active.");
        row.StrikesSince = on ? row.StrikesSince ?? Today : null;
        row.StrikesCarried = on ? row.StrikesCarried : StrikeState.FormatCarried([.. StrikeState.ParseCarried(row.StrikesCarried), .. carried ?? []]);
        row.WeekStart ??= System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
        return Task.CompletedTask;
    }

    public Task<EnrollmentEntity> EnrollAsync(
        string programId, int revision, string trackId, DateOnly startDate, TrackingMode mode = TrackingMode.Lenient, bool strikes = false)
    {
        if (FailEnroll)
        {
            return Task.FromException<EnrollmentEntity>(new InvalidOperationException("Insert failed."));
        }

        EnrollmentEntity entity = new()
        {
            Id = Guid.NewGuid(),
            ProgramId = programId,
            ProgramRevision = revision,
            TrackId = trackId,
            StartDate = startDate,
            CreatedAt = time.GetUtcNow(),
        };
        var modes = ModeTimeline.Starting(mode, startDate, Today);
        entity.Mode = modes.Current;
        entity.ModeHistory = modes.FormatHistory();
        entity.StrikesSince = strikes ? Today : null;
        entity.WeekStart = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
        _enrollments.Add(entity);
        return Task.FromResult(entity);
    }

    public Task SetModeAsync(Guid enrollmentId, TrackingMode mode)
    {
        var row = _enrollments.FirstOrDefault(e => e.Id == enrollmentId && e.EndedAt is null)
            ?? throw new InvalidOperationException("Not active.");
        var modes = ModeTimeline.Of(row).SwitchTo(mode, Today, row.StartDate);
        row.Mode = modes.Current;
        row.ModeHistory = modes.FormatHistory();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<EnrollmentEntity>> GetActiveEnrollmentsAsync() =>
        Task.FromResult<IReadOnlyList<EnrollmentEntity>>([.. _enrollments.Where(e => e.EndedAt is null)]);

    public Task<IReadOnlyList<EnrollmentEntity>> GetAllEnrollmentsAsync() =>
        Task.FromResult<IReadOnlyList<EnrollmentEntity>>([.. _enrollments]);

    public Task EndEnrollmentAsync(Guid enrollmentId, EnrollmentEndReason reason)
    {
        foreach (var e in _enrollments.Where(e => e.Id == enrollmentId))
        {
            e.EndedAt = time.GetUtcNow();
            e.EndReason = reason;
        }

        return Task.CompletedTask;
    }

    public async Task CrossSessionAsync(Guid enrollmentId, int dayIndex, int sessionIndex, DateOnly dayDate, string? inkJson = null, Guid? completionId = null)
    {
        if (!CrossingPolicy.CanCross(dayDate, Today))
        {
            throw new InvalidOperationException("Future day.");
        }

        if (CrossGate is { } gate)
        {
            await gate.Task;
        }

        Crosses.Add((dayIndex, sessionIndex, dayDate, inkJson));
        CrossesByEnrollment.Add((enrollmentId, dayIndex, sessionIndex));
        if (!_completions.Any(c => c.Enrollment == enrollmentId && c.Completion.DayIndex == dayIndex && c.Completion.SessionIndex == sessionIndex))
        {
            _completions.Add((enrollmentId, new(dayIndex, sessionIndex, completionId ?? Guid.NewGuid(), Today, inkJson, time.GetUtcNow(), OffsetMinutes: (int)time.GetLocalNow().Offset.TotalMinutes)));
        }
    }

    public List<(Guid Enrollment, IReadOnlyList<BackfillSession> Sessions)> Backfills { get; } = [];

    public Task BackfillAsync(Guid enrollmentId, IReadOnlyList<BackfillSession> sessions)
    {
        if (sessions.Any(s => !CrossingPolicy.CanCross(s.Date, Today)))
        {
            throw new InvalidOperationException("Future day.");
        }

        Backfills.Add((enrollmentId, sessions));
        AddBackfilled(enrollmentId, sessions);
        return Task.CompletedTask;
    }

    public Task<EnrollmentEntity> AddFinishedEnrollmentAsync(
        string programId, int revision, string trackId, DateOnly startDate, DateOnly endDate, IReadOnlyList<BackfillSession> sessions)
    {
        if (endDate < startDate || endDate > Today)
        {
            throw new ArgumentOutOfRangeException(nameof(endDate));
        }

        if (_enrollments.Any(e => e.ProgramId == programId && e.TrackId == trackId && e.StartDate == startDate
            && e.EndReason == EnrollmentEndReason.Finished && e.EndedAt is { } ended && DateOnly.FromDateTime(ended.UtcDateTime) == endDate))
        {
            throw new DuplicateFinishedProgramException();
        }

        EnrollmentEntity entity = new()
        {
            Id = Guid.NewGuid(),
            ProgramId = programId,
            ProgramRevision = revision,
            TrackId = trackId,
            StartDate = startDate,
            CreatedAt = time.GetUtcNow(),
            EndedAt = new DateTimeOffset(endDate.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero),
            EndReason = EnrollmentEndReason.Finished,
        };
        _enrollments.Add(entity);
        Backfills.Add((entity.Id, sessions));
        AddBackfilled(entity.Id, sessions);
        return Task.FromResult(entity);
    }

    private void AddBackfilled(Guid enrollmentId, IEnumerable<BackfillSession> sessions)
    {
        foreach (var s in sessions)
        {
            if (!_completions.Any(c => c.Enrollment == enrollmentId && c.Completion.DayIndex == s.DayIndex && c.Completion.SessionIndex == s.SessionIndex))
            {
                _completions.Add((enrollmentId, new(s.DayIndex, s.SessionIndex, Guid.NewGuid(), s.Date, null, time.GetUtcNow(), Backfilled: true, OffsetMinutes: (int)time.GetLocalNow().Offset.TotalMinutes)));
            }
        }
    }

    public Task UncrossSessionAsync(Guid enrollmentId, int dayIndex, int sessionIndex)
    {
        _completions.RemoveAll(c => c.Enrollment == enrollmentId && c.Completion.DayIndex == dayIndex && c.Completion.SessionIndex == sessionIndex);
        return Task.CompletedTask;
    }

    public Task<IReadOnlySet<(int Day, int Session)>> GetCompletedSessionsAsync(Guid enrollmentId) =>
        Task.FromResult<IReadOnlySet<(int Day, int Session)>>(Of(enrollmentId).Select(c => (c.DayIndex, c.SessionIndex)).ToHashSet());

    public Task<IReadOnlyList<CompletedSession>> GetCompletionsAsync(Guid enrollmentId) =>
        Task.FromResult<IReadOnlyList<CompletedSession>>([.. Of(enrollmentId).OrderBy(c => c.DayIndex).ThenBy(c => c.SessionIndex)]);

    public Task<IReadOnlyList<ScheduleShift>> GetShiftsAsync(Guid enrollmentId) =>
        Task.FromResult<IReadOnlyList<ScheduleShift>>([.. _shifts.Where(s => s.Enrollment == enrollmentId).Select(s => s.Shift)]);

    public Task ShiftScheduleAsync(Guid enrollmentId, DateOnly fromDate, int days, int dayCount, IReadOnlyList<ScheduleBreak>? breaks = null)
    {
        if (FailShifts)
        {
            throw new InvalidOperationException("Nothing left to shift.");
        }

        ShiftCalls.Add((fromDate, days, dayCount));
        _shifts.Add((enrollmentId, new(fromDate, days)));
        return Task.CompletedTask;
    }

    public Task RemoveLatestShiftAsync(Guid enrollmentId, ScheduleShift shift)
    {
        _shifts.RemoveAt(_shifts.FindLastIndex(s => s == (enrollmentId, shift)));
        return Task.CompletedTask;
    }

    public Task RemoveEndedEnrollmentAsync(Guid enrollmentId)
    {
        _enrollments.RemoveAll(e => e.Id == enrollmentId);
        _completions.RemoveAll(c => c.Enrollment == enrollmentId);
        _shifts.RemoveAll(s => s.Enrollment == enrollmentId);
        return Task.CompletedTask;
    }

    public Task<BonusWorkoutEntity> LogBonusAsync(string? workoutId, string title, DateOnly date, int? durationMinutes)
    {
        BonusWorkoutEntity entity = new() { Id = Guid.NewGuid(), WorkoutId = workoutId, Title = title, Date = date, DurationMinutes = durationMinutes };
        _bonuses.Add(entity);
        return Task.FromResult(entity);
    }

    public Task<IReadOnlyList<BonusWorkoutEntity>> GetBonusWorkoutsAsync(DateOnly from, DateOnly to) =>
        Task.FromResult<IReadOnlyList<BonusWorkoutEntity>>([.. _bonuses.Where(b => b.Date >= from && b.Date <= to)]);

    public Task RemoveBonusAsync(Guid id)
    {
        _bonuses.RemoveAll(b => b.Id == id);
        return Task.CompletedTask;
    }

    /// <summary>A completion as a sync pull brings it in.</summary>
    public void AddCompletion(Guid enrollmentId, CompletedSession completion) => _completions.Add((enrollmentId, completion));

    private IEnumerable<CompletedSession> Of(Guid enrollmentId) => _completions.Where(c => c.Enrollment == enrollmentId).Select(c => c.Completion);
}

internal sealed class FakeSyncedSettings : ISyncedSettings
{
    public Dictionary<string, string> Values { get; } = [];

    public Task<string?> GetAsync(string key) => Task.FromResult(Values.GetValueOrDefault(key));

    public Task<IReadOnlyDictionary<string, string>> GetByPrefixAsync(string prefix) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(Values.Where(v => v.Key.StartsWith(prefix, StringComparison.Ordinal)).ToDictionary());

    public Task SetAsync(string key, string value)
    {
        Values[key] = value;
        return Task.CompletedTask;
    }

    public HashSet<string> Seeded { get; } = [];

    public Task SeedAsync(string key, string value)
    {
        if (Values.TryAdd(key, value))
        {
            Seeded.Add(key);
        }

        return Task.CompletedTask;
    }
}

internal static class TestEnrollments
{
    public static ActiveEnrollmentService Create(
        ITrackingRepository repository,
        ICatalogService catalog,
        CommunityToolkit.Mvvm.Messaging.IMessenger messenger,
        ISyncedSettings? settings = null,
        ShowUp.Core.Entitlements.IEntitlementService? entitlements = null,
        ShowUp.Services.Settings.IAppPreferences? preferences = null,
        TimeProvider? time = null,
        ShowUp.Core.Sync.ISyncFreshness? freshness = null)
    {
        settings ??= new FakeSyncedSettings();
        if (repository is FakeTrackingRepository fake)
        {
            fake.Settings = settings;
        }

        return new(
            repository,
            catalog,
            settings,
            preferences ?? new ShowUp.Core.Tests.ViewModels.FakeAppPreferences(),
            entitlements ?? new ShowUp.Core.Tests.Entitlements.FakeEntitlementService { IsPro = true },
            messenger,
            time ?? (repository as FakeTrackingRepository)?.Time ?? TimeProvider.System,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ActiveEnrollmentService>.Instance,
            freshness);
    }
}

/// <summary>A device's sync freshness, moved by the test: <see cref="Synced"/> records a pass that started then.</summary>
internal sealed class FakeSyncFreshness : ShowUp.Core.Sync.ISyncFreshness
{
    public bool Applies { get; set; } = true;

    public DateTimeOffset? LastPassStartedAt { get; set; }

    public void Synced(DateTimeOffset started) => LastPassStartedAt = started;
}
