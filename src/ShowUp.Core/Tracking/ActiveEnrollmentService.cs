using System.Globalization;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using ShowUp.Core.Catalog;
using ShowUp.Core.CustomPrograms;
using ShowUp.Core.Entitlements;
using ShowUp.Core.Messages;
using ShowUp.Core.Storage;
using ShowUp.Core.Sync;
using ShowUp.Services.Settings;

namespace ShowUp.Core.Tracking;

public sealed partial class ActiveEnrollmentService : IActiveEnrollmentService
{
    /// <summary>Synced: the program a lapsed user keeps is the same on every device.</summary>
    public const string PrimaryKey = "primary-enrollment";

    /// <summary>
    /// Synced, one per struck-out program: its moment was dismissed (<see cref="StruckOutSeen"/>) or Start again was taken
    /// (<see cref="StruckOutStartedAgain"/>), so no device shows it again; <see cref="StruckOutReopened"/> once it was reopened.
    /// </summary>
    public const string StruckOutShownPrefix = "struck-out-shown:";

    public const string StruckOutSeen = "seen";

    public const string StruckOutStartedAgain = "start-again";

    public const string StruckOutReopened = "reopened";

    private readonly ITrackingRepository _repository;
    private readonly ICatalogService _catalog;
    private readonly ISyncedSettings _settings;
    private readonly IAppPreferences _preferences;
    private readonly IEntitlementService _entitlements;
    private readonly IMessenger _messenger;
    private readonly TimeProvider _time;
    private readonly ILogger<ActiveEnrollmentService> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SemaphoreSlim _strikeGate = new(1, 1);
    private readonly ISyncFreshness? _freshness;
    // Replaced whole after each load, so IsReadOnly (synchronous, any thread) never sees a half-updated state.
    private volatile Snapshot _snapshot = new([], null);
    private int _version;
    private int _loadedVersion = -1;
    private DateOnly _loadedOn;

    public ActiveEnrollmentService(
        ITrackingRepository repository,
        ICatalogService catalog,
        ISyncedSettings settings,
        IAppPreferences preferences,
        IEntitlementService entitlements,
        IMessenger messenger,
        TimeProvider time,
        ILogger<ActiveEnrollmentService> logger,
        ISyncFreshness? freshness = null)
    {
        _freshness = freshness;
        _repository = repository;
        _catalog = catalog;
        _settings = settings;
        _preferences = preferences;
        _entitlements = entitlements;
        _messenger = messenger;
        _time = time;
        _logger = logger;

        // Read-only state follows Pro; pages re-read it on the tracking message.
        _entitlements.Changed += (_, _) => _messenger.Send(new TrackingChangedMessage());
        _messenger.Register<ActiveEnrollmentService, DataChangedMessage>(this, static (r, _) => r.Invalidate());
    }

    /// <summary>Stored data changed behind this service's back: the next read loads again.</summary>
    public void Invalidate() => Interlocked.Increment(ref _version);

    /// <summary>Per device (<see cref="IAppPreferences"/>): each device's Calendar can show a different program.</summary>
    public Guid? SelectedEnrollmentId => _preferences.SelectedEnrollmentId;

    public async Task<IReadOnlyList<ActiveEnrollment>> GetAllAsync()
    {
        await _gate.WaitAsync();
        try
        {
            // A write during the load bumps the version, so the next call loads again.
            // An open break grows by a day at midnight, so yesterday's calendars are stale.
            var version = Volatile.Read(ref _version);
            var today = Today;
            if (_loadedVersion != version || _loadedOn != today)
            {
                _snapshot = new(await LoadAsync(await _repository.GetActiveEnrollmentsAsync()), ParseId(await _settings.GetAsync(PrimaryKey)));
                _loadedVersion = version;
                _loadedOn = today;
            }

            return _snapshot.All;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<ActiveEnrollment>> GetHistoryAsync()
    {
        var all = await LoadAsync(await _repository.GetAllEnrollmentsAsync());
        return
        [
            .. all.Where(e => e.Enrollment.EndedAt is null),
            .. all.Where(e => e.Enrollment.EndedAt is not null).OrderByDescending(e => e.Enrollment.EndedAt),
        ];
    }

    public Task<IReadOnlyList<CompletedSession>> GetHistoryCompletionsAsync(Guid enrollmentId) =>
        _repository.GetCompletionsAsync(enrollmentId);

    public async Task<ActiveEnrollment?> GetSelectedAsync()
    {
        var all = await GetAllAsync();
        var selected = SelectedEnrollmentId;
        return all.FirstOrDefault(e => e.Id == selected) ?? all.FirstOrDefault();
    }

    public async Task<ActiveEnrollment?> GetAsync(Guid enrollmentId) =>
        (await GetAllAsync()).FirstOrDefault(e => e.Id == enrollmentId);

    public async Task SelectAsync(Guid enrollmentId)
    {
        if (await GetAsync(enrollmentId) is null)
        {
            throw new InvalidOperationException($"Enrollment {enrollmentId} is not active.");
        }

        _preferences.SelectedEnrollmentId = enrollmentId;
        _messenger.Send(new TrackingChangedMessage());
    }

    public async Task<ActiveEnrollment?> GetPrimaryAsync()
    {
        await GetAllAsync();
        return _snapshot.Primary;
    }

    public async Task<bool> HasPrimaryChoiceAsync()
    {
        await GetAllAsync();
        var snapshot = _snapshot;
        return snapshot.All.Any(e => e.Id == snapshot.PrimaryId);
    }

    public async Task SetPrimaryAsync(Guid enrollmentId)
    {
        if (await GetAsync(enrollmentId) is null)
        {
            throw new InvalidOperationException($"Enrollment {enrollmentId} is not active.");
        }

        await _settings.SetAsync(PrimaryKey, enrollmentId.ToString("D"));
        NotifyChanged();
    }

    public bool IsReadOnly(ActiveEnrollment enrollment)
    {
        ArgumentNullException.ThrowIfNull(enrollment);
        var snapshot = _snapshot;
        return !_entitlements.IsPro
            && snapshot.All.Count > FeatureGate.MaxActivePrograms(isPro: false)
            && snapshot.Primary?.Id != enrollment.Id;
    }

    public async Task<IReadOnlyList<CompletedSession>> GetCompletionsAsync(Guid enrollmentId) =>
        await GetAsync(enrollmentId) is { } active ? await _repository.GetCompletionsAsync(active.Id) : [];

    public async Task<IReadOnlyList<BonusWorkoutEntity>> GetBonusWorkoutsAsync(Guid enrollmentId) =>
        await GetAsync(enrollmentId) is { } active
            ? await _repository.GetBonusWorkoutsAsync(active.Calendar.DateOf(0), active.Calendar.EndDate)
            : [];

    public async Task<ActiveEnrollment> EnrollAsync(
        WorkoutProgram program, ProgramTrack track, DateOnly startDate, TrackingMode mode = TrackingMode.Lenient, bool strikes = false)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(track);
        EnsureStartable(program);

        if ((await GetAllAsync()).Count >= FeatureGate.MaxActivePrograms(_entitlements.IsPro))
        {
            throw new InvalidOperationException("Free runs one program at a time; replace the active one instead.");
        }

        var created = await _repository.EnrollAsync(program.Id, program.Revision, track.Id, startDate, mode, strikes);
        _preferences.SelectedEnrollmentId = created.Id;
        NotifyChanged();
        return await GetAsync(created.Id) ?? throw new InvalidOperationException($"Enrollment in '{program.Id}' could not be resolved.");
    }

    public async Task<ActiveEnrollment> ReplaceAsync(
        Guid enrollmentId,
        EnrollmentEndReason reason,
        WorkoutProgram program,
        ProgramTrack track,
        DateOnly startDate,
        TrackingMode mode = TrackingMode.Lenient,
        bool strikes = false)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(track);
        EnsureStartable(program);

        // A read-only program stays as it was until Pro is back; restarting it would edit it.
        var old = await RequireWritableAsync(enrollmentId);
        var wasPrimary = _snapshot.PrimaryId == old.Id;
        EnrollmentEntity created;
        try
        {
            created = await _repository.ReplaceEnrollmentAsync(old.Id, reason, program.Id, program.Revision, track.Id, startDate, mode, strikes);
        }
        catch
        {
            NotifyChanged();
            throw;
        }

        _preferences.SelectedEnrollmentId = created.Id;
        if (wasPrimary)
        {
            await _settings.SetAsync(PrimaryKey, created.Id.ToString("D"));
        }

        NotifyChanged();
        return await GetAsync(created.Id) ?? throw new InvalidOperationException($"Enrollment in '{program.Id}' could not be resolved.");
    }

    public async Task EndAsync(Guid enrollmentId, EnrollmentEndReason reason)
    {
        var active = await RequireAsync(enrollmentId);
        await _repository.EndEnrollmentAsync(active.Id, reason);
        NotifyChanged();
    }

    public async Task CatchUpAsync(Guid enrollmentId, int days)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(days);
        var active = await RequireWritableAsync(enrollmentId);
        if (!TrackingRules.For(active, _time).OffersCatchUp)
        {
            throw new InvalidOperationException("Strict tracking doesn't mark days done in bulk.");
        }

        var count = Math.Min(days, active.Calendar.DayCount);
        if (count == 0)
        {
            return;
        }

        await _repository.BackfillAsync(active.Id, [.. RequiredSessions(active.Track, count, active.Calendar.DateOf)]);
        NotifyChanged();
    }

    public async Task<Guid> AddFinishedAsync(WorkoutProgram program, ProgramTrack track, DateOnly startDate, DateOnly endDate)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(track);
        ArgumentOutOfRangeException.ThrowIfLessThan(endDate, startDate);

        var dayCount = _catalog.GetTrackDays(track).Count;
        var sessions = RequiredSessions(track, dayCount, day => Min(startDate.AddDays(day), endDate));
        var created = await _repository.AddFinishedEnrollmentAsync(program.Id, program.Revision, track.Id, startDate, endDate, [.. sessions]);
        NotifyChanged();
        return created.Id;
    }

    public async Task<bool> FinishAsync(Guid enrollmentId)
    {
        // Like EndAsync, allowed while read-only: it records what was done and changes no tracking.
        var active = await RequireAsync(enrollmentId);
        if (!MilestoneDetector.IsProgramComplete(await StatusesAsync(active)))
        {
            return false;
        }

        await _repository.EndEnrollmentAsync(active.Id, EnrollmentEndReason.Finished);
        NotifyChanged();
        return true;
    }

    public async Task SetModeAsync(Guid enrollmentId, TrackingMode mode)
    {
        var active = await RequireWritableAsync(enrollmentId);
        await _repository.SetModeAsync(active.Id, mode);
        NotifyChanged();
    }

    public async Task SetStrikesAsync(Guid enrollmentId, bool on)
    {
        var active = await RequireWritableAsync(enrollmentId);
        var strikes = on ? StrikeTally.None : await StrikesAsync(active);
        if (strikes.Count > 0)
        {
            throw new InvalidOperationException("Three strikes can't be turned off once there's a strike.");
        }

        // Off is a pause: what struck so far is carried (nothing, today), and the days while it's off never count.
        await _repository.SetStrikesAsync(active.Id, on, [.. strikes.Days.Select(d => d.DayIndex)]);
        NotifyChanged();
    }

    public async Task<IReadOnlyList<Guid>> StrikeOutAsync()
    {
        await _strikeGate.WaitAsync();
        try
        {
            return await EnforceStrikesAsync();
        }
        finally
        {
            _strikeGate.Release();
        }
    }

    private async Task<IReadOnlyList<Guid>> EnforceStrikesAsync()
    {
        await GetAllAsync();
        var history = await GetHistoryAsync();
        List<Guid> ended = [];
        bool changed = false;
        var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        foreach (var record in history.Where(r => r.Enrollment.HasStrikes))
        {
            var enrollment = record.Enrollment;
            if (enrollment.EndedAt is null)
            {
                // Started again already: a stale edit on another device revived it. It stays ended, read-only or not.
                if (history.Any(h => h.Id == EnrollmentIds.RestartOf(record.Id)))
                {
                    changed |= await _repository.FailEnrollmentAsync(record.Id, StrikeState.ParseCarried(enrollment.StrikesAtEnd));
                    continue;
                }

                // Days while it's read-only (Pro lapsed) never count: pause on the first sight of it, resume once writable. At most
                // one flip a day, so two devices that disagree about Pro don't write back and forth on every sync.
                var readOnly = IsReadOnly(record);
                if (readOnly != (enrollment.StrikesPausedOn is not null)
                    && !(readOnly && enrollment.StrikesSince == today)
                    && !(!readOnly && enrollment.StrikesPausedOn == today))
                {
                    var carried = readOnly ? (await StrikesAsync(record)).Days.Select(d => d.DayIndex).ToList() : [];
                    await _repository.SetStrikesPausedAsync(record.Id, readOnly, carried);
                    changed = true;
                    continue;
                }

                if (!readOnly
                    && enrollment.StrikesPausedOn is null
                    && await StrikesAsync(record) is { Final: { } final } strikes
                    && SyncedSince(TrackingRules.StrikeCloseOf(final.Date))
                    && await _repository.FailEnrollmentAsync(record.Id, [.. strikes.Days.Select(d => d.DayIndex)]))
                {
                    _logger.LogInformation("Enrollment {EnrollmentId} struck out.", record.Id);
                    ended.Add(record.Id);
                    changed = true;
                }
            }
            else if (await ReopenEvidenceAsync(record, history) is { } remaining
                && await _repository.ReopenFailedAsync(record.Id, remaining))
            {
                // It goes on like after a pause: the strikes that still stand are kept and counting starts today, so its days spent
                // ended never count.
                _logger.LogInformation("Enrollment {EnrollmentId} reopened: fewer than three strikes after all.", record.Id);
                changed = true;
                if (await _settings.GetAsync(StruckOutShownPrefix + record.Id.ToString("D")) is not null)
                {
                    await _settings.SetAsync(StruckOutShownPrefix + record.Id.ToString("D"), StruckOutReopened);
                }
            }
        }

        if (changed)
        {
            NotifyChanged();
        }

        if (ended.Count > 0)
        {
            _messenger.Send(new StruckOutMessage());
        }

        return ended;
    }

    /// <summary>How long after a cut-off the sync pass that confirms it must start, so a cross pushed right at it is pulled.</summary>
    public static readonly TimeSpan SyncMargin = TimeSpan.FromMinutes(5);

    /// <summary>
    /// The strike days when a struck-out program should be reopened, else null. Evidence only: recounted as of the cut-off of
    /// the latest strike day stored when it struck out, with the crosses there are now (each judged on its own device's clock,
    /// so zone-independent), the strikes differ from the stored ones and are fewer than three: an on-time cross from an offline
    /// device arrived (on a strike day, or on a lenient day whose grace then moves). The same crosses always recount the same,
    /// so without a new cross it never happens. Never once the user moved on: a program they started at or after the end, or
    /// Start again taken.
    /// </summary>
    private async Task<IReadOnlyList<int>?> ReopenEvidenceAsync(ActiveEnrollment record, IReadOnlyList<ActiveEnrollment> history)
    {
        var enrollment = record.Enrollment;
        if (enrollment is not { EndReason: EnrollmentEndReason.Failed, EndedAt: { } endedAt }
            || StrikeState.ParseCarried(enrollment.StrikesAtEnd) is not { Count: > 0 } atEnd
            || await _settings.GetAsync(StruckOutShownPrefix + record.Id.ToString("D")) == StruckOutStartedAgain)
        {
            return null;
        }

        foreach (var other in history.Where(h => h.Id != record.Id && h.Enrollment.CreatedAt >= endedAt))
        {
            if (!await AddedAsFinishedAsync(other))
            {
                return null;
            }
        }

        var (statuses, completions) = await DaysAsync(record);
        var latest = atEnd.Where(day => day < statuses.Count).Select(day => statuses[day].Date).DefaultIfEmpty().Max();
        if (latest == default || StrikeState.Of(enrollment) is not { } state)
        {
            return null;
        }

        TrackingRules asOfEnd = new(
            ModeTimeline.Of(enrollment),
            TrackingRules.StrikeCloseOf(latest),
            enrollment.WeekStart ?? CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek,
            state);
        List<int> recount = [.. StrikeCalculator.Of(statuses, completions, asOfEnd).Days.Select(d => d.DayIndex)];
        return recount.Count < StrikeCalculator.Limit && !recount.SequenceEqual(atEnd) ? recount : null;
    }

    // A program added as finished before the app (#102) is created already ended, every cross backfilled: no moving on.
    private async Task<bool> AddedAsFinishedAsync(ActiveEnrollment record)
    {
        if (record.Enrollment.EndReason != EnrollmentEndReason.Finished)
        {
            return false;
        }

        var completions = await _repository.GetCompletionsAsync(record.Id);
        return completions.Count > 0 && completions.All(c => c.Backfilled);
    }

    // With sync on, this device's data proves nothing about a moment until a sync pass that started after it (with a margin)
    // has finished.
    private bool SyncedSince(DateTime localMoment)
    {
        if (_freshness is not { Applies: true } freshness)
        {
            return true;
        }

        var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localMoment, DateTimeKind.Unspecified), _time.LocalTimeZone);
        return freshness.LastPassStartedAt is { } started && started.UtcDateTime >= utc + SyncMargin;
    }

    public async Task<int> StrikesAfterUncrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex)
    {
        if (await GetAsync(enrollmentId) is not { Enrollment.HasStrikes: true } active)
        {
            return 0;
        }

        var (statuses, completions) = await DaysAsync(active);
        var rules = TrackingRules.For(active, _time);
        var after = StrikeCalculator.AfterUncross(statuses, completions, rules, dayIndex, sessionIndex).Count;
        return after > StrikeCalculator.Of(statuses, completions, rules).Count ? after : 0;
    }

    public async Task<StruckOutProgram?> GetStruckOutAsync()
    {
        var history = await GetHistoryAsync();
        foreach (var failed in history.Where(e => e.Enrollment is { EndReason: EnrollmentEndReason.Failed, EndedAt: not null }))
        {
            var marker = await _settings.GetAsync(StruckOutShownPrefix + failed.Id.ToString("D"));
            if (StartedAgain(failed, history) || (marker is not null && marker != StruckOutReopened)
                || await ReopenEvidenceAsync(failed, history) is not null)
            {
                continue;
            }

            var (statuses, completions) = await DaysAsync(failed);
            return new(failed, statuses, StrikeCalculator.Of(statuses, completions, TrackingRules.AtEnd(failed.Enrollment, _time)));
        }

        return null;
    }

    public async Task MarkStruckOutShownAsync(Guid failedEnrollmentId, bool startedAgain)
    {
        var key = StruckOutShownPrefix + failedEnrollmentId.ToString("D");
        if (startedAgain)
        {
            await _settings.SetAsync(key, StruckOutStartedAgain);
        }
        else if (await _settings.GetAsync(key) != StruckOutStartedAgain)
        {
            await _settings.SetAsync(key, StruckOutSeen);
        }
    }

    public async Task<ActiveEnrollment> StartAgainAsync(Guid failedEnrollmentId)
    {
        var history = await GetHistoryAsync();
        var failed = history.FirstOrDefault(e => e.Id == failedEnrollmentId && e.Enrollment.EndReason == EnrollmentEndReason.Failed)
            ?? throw new InvalidOperationException($"Enrollment {failedEnrollmentId} didn't strike out.");
        var restartId = EnrollmentIds.RestartOf(failed.Id);
        if (await GetAsync(restartId) is { } already)
        {
            await SelectAsync(already.Id);
            await MarkStruckOutShownAsync(failed.Id, startedAgain: true);
            return already;
        }

        // The latest revision, like starting it from Programs; the pinned one when the catalog dropped the program.
        var program = await _catalog.GetProgramAsync(failed.Program.Id) ?? failed.Program;
        var track = program.Tracks.FirstOrDefault(t => t.Id == failed.Track.Id)
            ?? throw new InvalidOperationException($"Track '{failed.Track.Id}' is no longer in '{program.Id}'.");
        EnsureStartable(program);
        if ((await GetAllAsync()).Count >= FeatureGate.MaxActivePrograms(_entitlements.IsPro))
        {
            throw new InvalidOperationException("Free runs one program at a time.");
        }

        var wasPrimary = ParseId(await _settings.GetAsync(PrimaryKey)) == failed.Id;
        var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        var created = await _repository.RestartEnrollmentAsync(failed.Id, program.Id, program.Revision, track.Id, today, failed.Enrollment.Mode);

        // Only once it's really there: a failed restart leaves the moment (and a reopen) possible.
        await MarkStruckOutShownAsync(failed.Id, startedAgain: true);
        _preferences.SelectedEnrollmentId = created.Id;
        if (wasPrimary)
        {
            await _settings.SetAsync(PrimaryKey, created.Id.ToString("D"));
        }

        NotifyChanged();
        return await GetAsync(created.Id) ?? throw new InvalidOperationException($"Enrollment in '{program.Id}' could not be resolved.");
    }

    // Started again (here or on another device), or the same program started anew after it struck out.
    private static bool StartedAgain(ActiveEnrollment failed, IReadOnlyList<ActiveEnrollment> history) =>
        history.Any(e => e.Id == EnrollmentIds.RestartOf(failed.Id)
            || (e.Enrollment.ProgramId == failed.Enrollment.ProgramId && e.Enrollment.CreatedAt > failed.Enrollment.EndedAt));

    public async Task CrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex, string? inkJson = null, Guid? completionId = null)
    {
        var active = await RequireWritableAsync(enrollmentId);
        var date = active.Calendar.DateOf(dayIndex);
        if (!TrackingRules.For(active, _time).CanCross(date))
        {
            throw new InvalidOperationException($"Day {dayIndex + 1} ({date}) can't be crossed in this mode now.");
        }

        await _repository.CrossSessionAsync(active.Id, dayIndex, sessionIndex, active.Calendar.DateOf(dayIndex), inkJson, completionId);
        NotifyChanged();
    }

    public async Task UncrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex)
    {
        var active = await RequireWritableAsync(enrollmentId);
        await _repository.UncrossSessionAsync(active.Id, dayIndex, sessionIndex);
        NotifyChanged();
    }

    public async Task ShiftAsync(Guid enrollmentId, DateOnly fromDate, int days)
    {
        var active = await RequireWritableAsync(enrollmentId);
        if (active.Calendar.CurrentBreak is not null)
        {
            throw new InvalidOperationException("The schedule can't shift during a break.");
        }

        if (!TrackingRules.For(active, _time).CanShift(await StatusesAsync(active)))
        {
            throw new InvalidOperationException("Strict tracking doesn't shift over a missed day.");
        }

        await _repository.ShiftScheduleAsync(active.Id, fromDate, days, active.Calendar.DayCount, active.Calendar.Breaks);
        NotifyChanged();
    }

    public async Task RemoveFromHistoryAsync(Guid enrollmentId)
    {
        var history = await GetHistoryAsync();
        if (history.FirstOrDefault(e => e.Id == enrollmentId) is not { } record)
        {
            return;
        }

        if (record.Enrollment.EndedAt is null)
        {
            throw new InvalidOperationException($"Enrollment {enrollmentId} is still active.");
        }

        // Starting this one is what settled a program that struck out before it; without it, that one could reopen.
        if (!await AddedAsFinishedAsync(record))
        {
            foreach (var failed in history.Where(h => h.Id != record.Id
                && h.Enrollment is { EndReason: EnrollmentEndReason.Failed, EndedAt: { } ended } && record.Enrollment.CreatedAt >= ended))
            {
                await MarkStruckOutShownAsync(failed.Id, startedAgain: true);
            }
        }

        await _repository.RemoveEndedEnrollmentAsync(enrollmentId);
        await ForgetBreaksAsync(enrollmentId);
        NotifyChanged();
    }

    public async Task RemoveLatestShiftAsync(Guid enrollmentId, ScheduleShift shift)
    {
        var active = await RequireWritableAsync(enrollmentId);
        if (!TrackingRules.For(active, _time).CanRemoveLatestShift(active.Calendar, await StatusesAsync(active)))
        {
            throw new InvalidOperationException("The latest shift can't be taken back any more.");
        }

        await _repository.RemoveLatestShiftAsync(active.Id, shift);
        NotifyChanged();
    }

    public Task<IReadOnlyList<BonusWorkoutEntity>> GetBonusWorkoutsAsync(DateOnly from, DateOnly to) =>
        _repository.GetBonusWorkoutsAsync(from, to);

    public async Task<BonusWorkoutEntity> LogBonusAsync(string? workoutId, string title, DateOnly date, int? durationMinutes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        var entity = await _repository.LogBonusAsync(workoutId, title.Trim(), date, durationMinutes);
        NotifyChanged();
        return entity;
    }

    public async Task RemoveBonusAsync(Guid id)
    {
        await _repository.RemoveBonusAsync(id);
        NotifyChanged();
    }

    private async Task<ActiveEnrollment> RequireAsync(Guid enrollmentId) =>
        await GetAsync(enrollmentId) ?? throw new InvalidOperationException($"Enrollment {enrollmentId} is not active.");

    private async Task<ActiveEnrollment> RequireWritableAsync(Guid enrollmentId)
    {
        var active = await RequireAsync(enrollmentId);
        return IsReadOnly(active) ? throw new EnrollmentReadOnlyException(enrollmentId) : active;
    }

    // A lapse leaves custom programs visible but read-only, so they can't be started again.
    private void EnsureStartable(WorkoutProgram program)
    {
        if (program.IsCustom && !FeatureGate.CanUse(ProFeature.CustomSchedules, _entitlements.IsPro))
        {
            throw new CustomProgramLockedException();
        }
    }

    private IEnumerable<BackfillSession> RequiredSessions(ProgramTrack track, int dayCount, Func<int, DateOnly> dateOf)
    {
        var days = _catalog.GetTrackDays(track);
        for (int day = 0; day < Math.Min(dayCount, days.Count); day++)
        {
            for (int session = 0; session < days[day].Sessions.Count; session++)
            {
                if (!days[day].Sessions[session].Optional)
                {
                    yield return new(day, session, dateOf(day));
                }
            }
        }
    }

    private async Task<StrikeTally> StrikesAsync(ActiveEnrollment active)
    {
        var (statuses, completions) = await DaysAsync(active);
        return StrikeCalculator.Of(statuses, completions, TrackingRules.For(active, _time));
    }

    private async Task<(IReadOnlyList<DayStatus> Statuses, IReadOnlyList<CompletedSession> Completions)> DaysAsync(ActiveEnrollment active)
    {
        var workouts = (await _catalog.GetCatalogAsync()).WorkoutsById;
        var completions = await _repository.GetCompletionsAsync(active.Id);
        var statuses = ProgressCalculator.Build(active.Track, workouts, active.Calendar, completions.Select(c => (c.DayIndex, c.SessionIndex)).ToHashSet());
        return (statuses, completions);
    }

    private async Task<IReadOnlyList<DayStatus>> StatusesAsync(ActiveEnrollment active)
    {
        var workouts = (await _catalog.GetCatalogAsync()).WorkoutsById;
        var completed = await _repository.GetCompletedSessionsAsync(active.Id);
        return ProgressCalculator.Build(active.Track, workouts, active.Calendar, completed);
    }

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;

    private static Guid? ParseId(string? value) => Guid.TryParse(value, out var id) ? id : null;

    // Newest first. A pinned revision that left the catalog falls back to the latest one (warned);
    // an enrollment whose program or track is gone entirely is skipped, not fatal.
    private async Task<IReadOnlyList<ActiveEnrollment>> LoadAsync(IReadOnlyList<EnrollmentEntity> enrollments)
    {
        List<ActiveEnrollment> result = [];
        var breaks = await LoadBreaksAsync();
        foreach (var enrollment in enrollments.OrderByDescending(e => e.CreatedAt))
        {
            var program = await _catalog.GetProgramAsync(enrollment.ProgramId, enrollment.ProgramRevision);
            if (program is null && await _catalog.GetProgramAsync(enrollment.ProgramId) is { } latest)
            {
                _logger.LogWarning(
                    "Program '{ProgramId}' revision {Pinned} is not in the catalog; using revision {Latest}.",
                    enrollment.ProgramId,
                    enrollment.ProgramRevision,
                    latest.Revision);
                program = latest;
            }

            if (program?.Tracks.FirstOrDefault(t => t.Id == enrollment.TrackId) is not { } track)
            {
                continue;
            }

            var dayCount = _catalog.GetTrackDays(track).Count;
            if (dayCount == 0)
            {
                continue;
            }

            var shifts = await _repository.GetShiftsAsync(enrollment.Id);
            result.Add(new(enrollment, program, track, CalendarOf(enrollment, dayCount, shifts, breaks[enrollment.Id])));
        }

        return result;
    }

    private sealed record Snapshot(IReadOnlyList<ActiveEnrollment> All, Guid? PrimaryId)
    {
        /// <summary>The stored choice while it's active, else the most recently started.</summary>
        public ActiveEnrollment? Primary { get; } = All.FirstOrDefault(e => e.Id == PrimaryId) ?? All.FirstOrDefault();
    }

    private void NotifyChanged()
    {
        Interlocked.Increment(ref _version);
        _messenger.Send(new TrackingChangedMessage());
    }
}
