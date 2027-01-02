using System.Globalization;
using ShowUp.Core.Tracking;
using SQLite;

namespace ShowUp.Core.Storage;

public sealed class SqliteTrackingRepository(
    ShowUpDatabase db,
    TimeProvider time,
    IUserScope user,
    IDeviceIdProvider device) : SqliteRepositoryBase(db, time, user, device), ITrackingRepository
{
    public async Task<EnrollmentEntity> EnrollAsync(
        string programId, int revision, string trackId, DateOnly startDate, TrackingMode mode = TrackingMode.Lenient, bool strikes = false)
    {
        var connection = await ConnectAsync();
        var entity = Stamp(NewEnrollment(programId, revision, trackId, startDate, mode, strikes));
        await InsertAsync(connection, entity);
        return entity;
    }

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
        var connection = await ConnectAsync();
        var entity = Stamp(NewEnrollment(programId, revision, trackId, startDate, mode, strikes));
        await connection.RunInTransactionAsync(c =>
        {
            if (c.Find<EnrollmentEntity>(endEnrollmentId) is { } old && IsVisible(old))
            {
                old.EndedAt = UtcNow;
                old.EndReason = reason;
                Touch(c, old);
            }

            Insert(c, entity);
        });
        return entity;
    }

    public async Task<EnrollmentEntity> RestartEnrollmentAsync(
        Guid failedEnrollmentId, string programId, int revision, string trackId, DateOnly startDate, TrackingMode mode)
    {
        var id = EnrollmentIds.RestartOf(failedEnrollmentId);
        var entity = Stamp(NewEnrollment(programId, revision, trackId, startDate, mode, strikes: true));
        EnrollmentEntity result = entity;
        var connection = await ConnectAsync();
        await connection.RunInTransactionAsync(c =>
        {
            switch (c.Find<EnrollmentEntity>(id))
            {
                case { } existing when IsVisible(existing):
                    result = existing;
                    return;
                case null:
                    entity.Id = id;
                    break;
            }

            // A deleted or foreign row holds the id: the new one gets its own.
            Insert(c, entity);
        });
        return result;
    }

    public async Task<IReadOnlyList<EnrollmentEntity>> GetActiveEnrollmentsAsync()
    {
        var connection = await ConnectAsync();
        var rows = await QueryAsync<EnrollmentEntity>(connection, e => e.DeletedAt == null && e.EndedAt == null);
        return rows.OrderBy(e => e.CreatedAt).ToList();
    }

    public async Task<IReadOnlyList<EnrollmentEntity>> GetAllEnrollmentsAsync()
    {
        var connection = await ConnectAsync();
        var rows = await QueryAsync<EnrollmentEntity>(connection, e => e.DeletedAt == null);
        return rows.OrderBy(e => e.CreatedAt).ToList();
    }

    public async Task EndEnrollmentAsync(Guid enrollmentId, EnrollmentEndReason reason)
    {
        var connection = await ConnectAsync();
        // Read inside the write: a sync may have replaced the row since any earlier read.
        await connection.RunInTransactionAsync(c =>
        {
            if (c.Find<EnrollmentEntity>(enrollmentId) is not { } row || !IsVisible(row))
            {
                return;
            }

            row.EndedAt = UtcNow;
            row.EndReason = reason;
            Touch(c, row);
        });
    }

    public async Task<bool> FailEnrollmentAsync(Guid enrollmentId, IReadOnlyList<int> strikeDays)
    {
        ArgumentNullException.ThrowIfNull(strikeDays);
        bool failed = false;
        var connection = await ConnectAsync();
        // Read inside the write: another device's end may have arrived by sync since the strikes were counted.
        await connection.RunInTransactionAsync(c =>
        {
            if (c.Find<EnrollmentEntity>(enrollmentId) is not { } row || !IsVisible(row) || row.EndedAt is not null || !row.HasStrikes)
            {
                return;
            }

            row.EndedAt = UtcNow;
            row.EndReason = EnrollmentEndReason.Failed;
            row.StrikesAtEnd = StrikeState.FormatCarried(strikeDays);
            Touch(c, row);
            failed = true;
        });
        return failed;
    }

    public async Task SetStrikesPausedAsync(Guid enrollmentId, bool paused, IReadOnlyList<int> carried)
    {
        ArgumentNullException.ThrowIfNull(carried);
        DateOnly today = Today;
        var connection = await ConnectAsync();
        await connection.RunInTransactionAsync(c =>
        {
            if (c.Find<EnrollmentEntity>(enrollmentId) is not { } row || !IsVisible(row) || row.EndedAt is not null || !row.HasStrikes)
            {
                return;
            }

            if (paused && row.StrikesPausedOn is null)
            {
                row.StrikesPausedOn = today;
                row.StrikesCarried = StrikeState.FormatCarried([.. StrikeState.ParseCarried(row.StrikesCarried), .. carried]);
            }
            else if (!paused && row.StrikesPausedOn is not null)
            {
                row.StrikesPausedOn = null;
                row.StrikesSince = today;
            }
            else
            {
                return;
            }

            Touch(c, row);
        });
    }

    public async Task<bool> ReopenFailedAsync(Guid enrollmentId, IReadOnlyList<int> carried, IReadOnlyDictionary<string, string>? settings = null)
    {
        ArgumentNullException.ThrowIfNull(carried);
        DateOnly today = Today;
        bool reopened = false;
        var connection = await ConnectAsync();
        await connection.RunInTransactionAsync(c =>
        {
            if (c.Find<EnrollmentEntity>(enrollmentId) is not { } row || !IsVisible(row) || row.EndReason != EnrollmentEndReason.Failed)
            {
                return;
            }

            row.EndedAt = null;
            row.EndReason = null;
            row.StrikesAtEnd = null;
            row.StrikesCarried = StrikeState.FormatCarried([.. StrikeState.ParseCarried(row.StrikesCarried), .. carried]);
            row.StrikesSince = today;
            row.StrikesPausedOn = null;
            Touch(c, row);
            foreach (var (key, value) in settings ?? new Dictionary<string, string>())
            {
                SetSetting(c, key, value);
            }

            reopened = true;
        });
        return reopened;
    }

    public async Task SetStrikesAsync(Guid enrollmentId, bool on, IReadOnlyList<int>? carried = null)
    {
        DateOnly today = Today;
        var connection = await ConnectAsync();
        await connection.RunInTransactionAsync(c =>
        {
            if (c.Find<EnrollmentEntity>(enrollmentId) is not { } row || !IsVisible(row) || row.EndedAt is not null)
            {
                throw new InvalidOperationException($"Enrollment {enrollmentId} does not exist or is not active.");
            }

            var weekStart = row.WeekStart ?? CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
            var since = on ? row.StrikesSinceDayNumber ?? today.DayNumber : (int?)null;
            var kept = on ? row.StrikesCarried : StrikeState.FormatCarried([.. StrikeState.ParseCarried(row.StrikesCarried), .. carried ?? []]);
            if (since == row.StrikesSinceDayNumber && kept == row.StrikesCarried && weekStart == row.WeekStart)
            {
                return;
            }

            row.StrikesSinceDayNumber = since;
            row.StrikesCarried = kept;
            row.StrikesPausedOn = null;
            row.WeekStart = weekStart;
            Touch(c, row);
        });
    }

    public async Task SetModeAsync(Guid enrollmentId, TrackingMode mode)
    {
        DateOnly today = Today;
        var connection = await ConnectAsync();
        // Read inside the write: a sync may have replaced the row since any earlier read.
        await connection.RunInTransactionAsync(c =>
        {
            if (c.Find<EnrollmentEntity>(enrollmentId) is not { } row || !IsVisible(row) || row.EndedAt is not null)
            {
                throw new InvalidOperationException($"Enrollment {enrollmentId} does not exist or is not active.");
            }

            // A program from before week starts were stored gets this device's now, so every device's grace agrees from here.
            var weekStart = row.WeekStart ?? CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
            var modes = ModeTimeline.Of(row).SwitchTo(mode, today, row.StartDate);
            if (modes.Current == row.Mode && modes.FormatHistory() == row.ModeHistory && weekStart == row.WeekStart)
            {
                return;
            }

            row.Mode = modes.Current;
            row.ModeHistory = modes.FormatHistory();
            row.WeekStart = weekStart;
            Touch(c, row);
        });
    }

    private EnrollmentEntity NewEnrollment(string programId, int revision, string trackId, DateOnly startDate, TrackingMode mode, bool strikes)
    {
        var modes = ModeTimeline.Starting(mode, startDate, Today);
        return new()
        {
            ProgramId = programId,
            ProgramRevision = revision,
            TrackId = trackId,
            StartDate = startDate,
            Mode = modes.Current,
            ModeHistory = modes.FormatHistory(),
            StrikesSince = strikes ? Today : null,
            WeekStart = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek,
        };
    }

    public async Task CrossSessionAsync(Guid enrollmentId, int dayIndex, int sessionIndex, DateOnly dayDate, string? inkJson = null, Guid? completionId = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dayIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(sessionIndex);

        DateOnly today = Today;
        if (!CrossingPolicy.CanCross(dayDate, today))
        {
            throw new InvalidOperationException($"Cannot cross a future day ({dayDate}).");
        }

        var connection = await ConnectAsync();
        await RequireActiveEnrollmentAsync(connection, enrollmentId);
        var existing = await MatchingCompletionsAsync(connection, enrollmentId, dayIndex, sessionIndex);
        if (existing.Count > 0)
        {
            return;
        }

        var entity = Stamp(new CompletionEntity
        {
            EnrollmentId = enrollmentId,
            DayIndex = dayIndex,
            SessionIndex = sessionIndex,
            CompletedOn = today,
            CompletedAt = UtcNow,
            CompletedOffsetMinutes = OffsetMinutes,
            InkJson = inkJson,
        });
        entity.Id = completionId ?? entity.Id;
        await InsertAsync(connection, entity);
    }

    public async Task BackfillAsync(Guid enrollmentId, IReadOnlyList<BackfillSession> sessions)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        DateOnly today = Today;
        foreach (var session in sessions)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(session.DayIndex);
            ArgumentOutOfRangeException.ThrowIfNegative(session.SessionIndex);
            if (!CrossingPolicy.CanCross(session.Date, today))
            {
                throw new InvalidOperationException($"Cannot cross a future day ({session.Date}).");
            }
        }

        var connection = await ConnectAsync();
        await connection.RunInTransactionAsync(c =>
        {
            if (c.Find<EnrollmentEntity>(enrollmentId) is not { } row || !IsVisible(row) || row.EndedAt is not null)
            {
                throw new InvalidOperationException($"Enrollment {enrollmentId} does not exist or is not active.");
            }

            var crossed = Query<CompletionEntity>(c, x => x.EnrollmentId == enrollmentId).Select(x => (x.DayIndex, x.SessionIndex)).ToHashSet();
            InsertBackfilled(c, enrollmentId, sessions.Where(s => !crossed.Contains((s.DayIndex, s.SessionIndex))));
        });
    }

    public async Task<EnrollmentEntity> AddFinishedEnrollmentAsync(
        string programId, int revision, string trackId, DateOnly startDate, DateOnly endDate, IReadOnlyList<BackfillSession> sessions)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(endDate, Today);
        ArgumentOutOfRangeException.ThrowIfLessThan(endDate, startDate);
        foreach (var session in sessions)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(session.DayIndex, nameof(sessions));
            ArgumentOutOfRangeException.ThrowIfNegative(session.SessionIndex, nameof(sessions));
            if (session.Date < startDate || session.Date > endDate)
            {
                throw new ArgumentOutOfRangeException(nameof(sessions), session.Date, "A session falls outside the program's dates.");
            }
        }

        var connection = await ConnectAsync();
        var entity = Stamp(new EnrollmentEntity
        {
            ProgramId = programId,
            ProgramRevision = revision,
            TrackId = trackId,
            StartDate = startDate,
            EndedAt = LocalNoonUtc(endDate),
            EndReason = EnrollmentEndReason.Finished,
            WeekStart = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek,
        });
        int startDay = startDate.DayNumber;
        await connection.RunInTransactionAsync(c =>
        {
            // Read inside the write, so a double tap can't record the same program twice.
            if (Query<EnrollmentEntity>(c, e => e.ProgramId == programId && e.TrackId == trackId && e.StartDayNumber == startDay)
                .Any(e => e.EndReason == EnrollmentEndReason.Finished && e.EndedAt is { } ended && LocalDateOf(ended) == endDate))
            {
                throw new DuplicateFinishedProgramException();
            }

            Insert(c, entity);
            InsertBackfilled(c, entity.Id, sessions.DistinctBy(s => (s.DayIndex, s.SessionIndex)));
        });
        return entity;
    }

    private void InsertBackfilled(SQLiteConnection connection, Guid enrollmentId, IEnumerable<BackfillSession> sessions)
    {
        foreach (var session in sessions)
        {
            Insert(connection, Stamp(new CompletionEntity
            {
                EnrollmentId = enrollmentId,
                DayIndex = session.DayIndex,
                SessionIndex = session.SessionIndex,
                CompletedOn = session.Date,
                CompletedAt = UtcNow,
                CompletedOffsetMinutes = OffsetMinutes,
                Backfilled = true,
            }));
        }
    }

    public async Task UncrossSessionAsync(Guid enrollmentId, int dayIndex, int sessionIndex)
    {
        var connection = await ConnectAsync();
        await RequireActiveEnrollmentAsync(connection, enrollmentId);
        // Every live row of the session, including one a sync brought in since the caller looked.
        await connection.RunInTransactionAsync(c => Tombstone(
            c,
            Query<CompletionEntity>(c, x => x.EnrollmentId == enrollmentId && x.DayIndex == dayIndex && x.SessionIndex == sessionIndex)));
    }

    public async Task<IReadOnlySet<(int Day, int Session)>> GetCompletedSessionsAsync(Guid enrollmentId)
    {
        var completions = await GetCompletionsAsync(enrollmentId);
        return completions.Select(c => (c.DayIndex, c.SessionIndex)).ToHashSet();
    }

    public async Task<IReadOnlyList<CompletedSession>> GetCompletionsAsync(Guid enrollmentId)
    {
        var connection = await ConnectAsync();
        var rows = await QueryAsync<CompletionEntity>(connection, c => c.EnrollmentId == enrollmentId && c.DeletedAt == null);
        return rows
            .GroupBy(c => (c.DayIndex, c.SessionIndex))
            .Select(g => g.OrderBy(c => c.CompletedAt).ThenBy(c => c.Id.ToString("D"), StringComparer.Ordinal).First())
            .OrderBy(c => c.DayIndex)
            .ThenBy(c => c.SessionIndex)
            .Select(c => new CompletedSession(c.DayIndex, c.SessionIndex, c.Id, c.CompletedOn, c.InkJson, c.CompletedAt, c.Backfilled, c.CompletedOffsetMinutes))
            .ToList();
    }

    public async Task<IReadOnlyList<ScheduleShift>> GetShiftsAsync(Guid enrollmentId)
    {
        var connection = await ConnectAsync();
        var rows = await QueryAsync<ScheduleShiftEntity>(connection, s => s.EnrollmentId == enrollmentId && s.DeletedAt == null);
        return OldestFirst(rows).Select(s => new ScheduleShift(s.FromDate, s.Days)).ToList();
    }

    public async Task RemoveEndedEnrollmentAsync(Guid enrollmentId)
    {
        var connection = await ConnectAsync();
        await connection.RunInTransactionAsync(c =>
        {
            if (c.Find<EnrollmentEntity>(enrollmentId) is not { } row || !IsVisible(row))
            {
                return;
            }

            if (row.EndedAt is null)
            {
                throw new InvalidOperationException($"Enrollment {enrollmentId} is still active.");
            }

            Tombstone(c, Query<CompletionEntity>(c, x => x.EnrollmentId == enrollmentId));
            Tombstone(c, Query<ScheduleShiftEntity>(c, x => x.EnrollmentId == enrollmentId));
            Tombstone(c, Query<NoteEntity>(c, x => x.EnrollmentId == enrollmentId));
            Tombstone(c, Query<MetricEntryEntity>(c, x => x.EnrollmentId == enrollmentId));
            Touch(c, row, delete: true);
        });
    }

    public async Task RemoveLatestShiftAsync(Guid enrollmentId, ScheduleShift shift)
    {
        ArgumentNullException.ThrowIfNull(shift);
        var connection = await ConnectAsync();
        await RequireActiveEnrollmentAsync(connection, enrollmentId);
        await connection.RunInTransactionAsync(c =>
        {
            var latest = OldestFirst(Query<ScheduleShiftEntity>(c, s => s.EnrollmentId == enrollmentId && s.DeletedAt == null)).LastOrDefault();
            if (latest is null || latest.FromDate != shift.FromDate || latest.Days != shift.Days)
            {
                throw new InvalidOperationException($"The shift by {shift.Days} days from {shift.FromDate} is no longer the latest.");
            }

            Touch(c, latest, delete: true);
        });
    }

    private static IOrderedEnumerable<ScheduleShiftEntity> OldestFirst(IEnumerable<ScheduleShiftEntity> shifts) =>
        shifts.OrderBy(s => s.CreatedAt).ThenBy(s => s.Id.ToString("D"), StringComparer.Ordinal);

    public async Task ShiftScheduleAsync(Guid enrollmentId, DateOnly fromDate, int days, int dayCount, IReadOnlyList<ScheduleBreak>? breaks = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(days, ScheduleShift.MaxDays);

        var connection = await ConnectAsync();
        EnrollmentEntity enrollment = await RequireActiveEnrollmentAsync(connection, enrollmentId);

        EnrollmentCalendar calendar = new(enrollment.StartDate, dayCount, await GetShiftsAsync(enrollmentId), breaks, Today);
        var completions = await GetCompletionsAsync(enrollmentId);
        int lastCrossed = completions.Where(c => c.DayIndex < dayCount).Select(c => c.DayIndex).DefaultIfEmpty(-1).Max();
        if (lastCrossed >= 0)
        {
            DateOnly earliest = calendar.DateOf(lastCrossed).AddDays(1);
            if (fromDate < earliest)
            {
                fromDate = earliest;
            }
        }

        if (fromDate > calendar.EndDate)
        {
            throw new InvalidOperationException($"Nothing left to shift from {fromDate}; the schedule ends on {calendar.EndDate}.");
        }

        var entity = Stamp(new ScheduleShiftEntity
        {
            EnrollmentId = enrollmentId,
            FromDate = fromDate,
            Days = days,
        });
        await InsertAsync(connection, entity);
    }

    public async Task<BonusWorkoutEntity> LogBonusAsync(string? workoutId, string title, DateOnly date, int? durationMinutes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (!CrossingPolicy.CanCross(date, Today))
        {
            throw new ArgumentOutOfRangeException(nameof(date), date, "A bonus workout can't be logged for a future day.");
        }

        var connection = await ConnectAsync();
        var entity = Stamp(new BonusWorkoutEntity
        {
            WorkoutId = workoutId,
            Title = title,
            Date = date,
            DurationMinutes = durationMinutes,
        });
        await InsertAsync(connection, entity);
        return entity;
    }

    public async Task<IReadOnlyList<BonusWorkoutEntity>> GetBonusWorkoutsAsync(DateOnly from, DateOnly to)
    {
        var connection = await ConnectAsync();
        int fromNumber = from.DayNumber;
        int toNumber = to.DayNumber;
        var rows = await QueryAsync<BonusWorkoutEntity>(
            connection,
            b => b.DeletedAt == null && b.DayNumber >= fromNumber && b.DayNumber <= toNumber);
        return rows.OrderBy(b => b.DayNumber).ThenBy(b => b.CreatedAt).ToList();
    }

    public async Task RemoveBonusAsync(Guid id)
    {
        var connection = await ConnectAsync();
        await connection.RunInTransactionAsync(c =>
        {
            if (c.Find<BonusWorkoutEntity>(id) is not { } row || !IsVisible(row))
            {
                return;
            }

            Touch(c, row, delete: true);
            Tombstone(c, Query<MetricEntryEntity>(c, m => m.BonusWorkoutId == id));
        });
    }

    // The crossing device's UTC offset now, stored with each cross (three strikes judges lateness on this clock).
    private int OffsetMinutes => (int)Clock.GetLocalNow().Offset.TotalMinutes;

    private async Task<EnrollmentEntity> RequireActiveEnrollmentAsync(SQLiteAsyncConnection connection, Guid enrollmentId)
    {
        var row = await connection.FindAsync<EnrollmentEntity>(enrollmentId);
        if (row is null || !IsVisible(row) || row.EndedAt is not null)
        {
            throw new InvalidOperationException($"Enrollment {enrollmentId} does not exist or is not active.");
        }

        return row;
    }

    private Task<List<CompletionEntity>> MatchingCompletionsAsync(
        SQLiteAsyncConnection connection, Guid enrollmentId, int dayIndex, int sessionIndex) =>
        QueryAsync<CompletionEntity>(
            connection,
            c => c.EnrollmentId == enrollmentId && c.DayIndex == dayIndex && c.SessionIndex == sessionIndex && c.DeletedAt == null);
}
