using ShowUp.Core.Storage;

namespace ShowUp.Core.Tracking;

public interface ITrackingRepository
{
    /// <param name="mode">Stored through <see cref="ModeTimeline.Starting"/>: strict with a past start governs from today.</param>
    /// <param name="strikes">Three strikes, counted from today.</param>
    Task<EnrollmentEntity> EnrollAsync(
        string programId, int revision, string trackId, DateOnly startDate, TrackingMode mode = TrackingMode.Lenient, bool strikes = false);

    /// <summary>Ends one enrollment and starts another in a single transaction: if the new one can't be stored, the old one stays active.</summary>
    Task<EnrollmentEntity> ReplaceEnrollmentAsync(
        Guid endEnrollmentId,
        EnrollmentEndReason reason,
        string programId,
        int revision,
        string trackId,
        DateOnly startDate,
        TrackingMode mode = TrackingMode.Lenient,
        bool strikes = false);

    /// <summary>
    /// Starts a struck-out program again with three strikes on, as <see cref="EnrollmentIds.RestartOf"/> the failed one: a second
    /// device starting the same one again writes the same row, so sync keeps one. Returns the existing row when it's already there.
    /// </summary>
    Task<EnrollmentEntity> RestartEnrollmentAsync(Guid failedEnrollmentId, string programId, int revision, string trackId, DateOnly startDate, TrackingMode mode);

    Task<IReadOnlyList<EnrollmentEntity>> GetActiveEnrollmentsAsync();

    /// <summary>Every enrollment that isn't deleted, ended ones included.</summary>
    Task<IReadOnlyList<EnrollmentEntity>> GetAllEnrollmentsAsync();

    Task EndEnrollmentAsync(Guid enrollmentId, EnrollmentEndReason reason);

    /// <summary>
    /// Ends the enrollment as <see cref="EnrollmentEndReason.Failed"/>, but only while it's active with three strikes on: an ended
    /// one (by any reason, on any device) is left as it is, so evaluating twice never ends it twice.
    /// </summary>
    /// <param name="strikeDays">The strike day indexes that ended it, stored as the evidence a reopen is judged against.</param>
    /// <returns>Whether this call ended it.</returns>
    Task<bool> FailEnrollmentAsync(Guid enrollmentId, IReadOnlyList<int> strikeDays);

    /// <summary>
    /// Pauses three strikes from today while the program is read-only, keeping the strike day indexes counted so far; a second
    /// pause keeps the first. Resuming counts from today again. Ended or unknown enrollments are left alone.
    /// </summary>
    Task SetStrikesPausedAsync(Guid enrollmentId, bool paused, IReadOnlyList<int> carried);

    /// <summary>
    /// Makes a struck-out enrollment active again, when the crosses show it didn't strike out after all. Like a resume after a
    /// pause: the strike day indexes as of the end are carried and strikes count from today, so days it spent wrongly ended
    /// never count. Only a <see cref="EnrollmentEndReason.Failed"/> one; anything else is left alone.
    /// </summary>
    /// <param name="settings">Synced settings stored in the same transaction (the break it goes on after), only when it's reopened.</param>
    /// <returns>Whether this call reopened it.</returns>
    Task<bool> ReopenFailedAsync(Guid enrollmentId, IReadOnlyList<int> carried, IReadOnlyDictionary<string, string>? settings = null);

    /// <summary>
    /// Turns three strikes on from today, or off. Off is like a pause: the strike day indexes so far are carried (kept for good)
    /// and the days while it's off never count; on again counts from that day. An inactive enrollment throws.
    /// </summary>
    Task SetStrikesAsync(Guid enrollmentId, bool on, IReadOnlyList<int>? carried = null);

    /// <summary>Switches the mode from today on (<see cref="ModeTimeline.SwitchTo"/>); an inactive enrollment throws.</summary>
    Task SetModeAsync(Guid enrollmentId, TrackingMode mode);

    /// <param name="inkJson">The user's drawn strokes (<c>InkCodec</c> JSON), or null for the marker X.</param>
    /// <param name="completionId">
    /// The new completion's id, when the caller needs it up front (the marker seed). Ignored when the session is already crossed.
    /// </param>
    Task CrossSessionAsync(Guid enrollmentId, int dayIndex, int sessionIndex, DateOnly dayDate, string? inkJson = null, Guid? completionId = null);

    /// <summary>
    /// Crosses days done before the app in one transaction, as backfilled: no ink, dated by <see cref="BackfillSession.Date"/>.
    /// Sessions already crossed are kept as they are; a future date or an inactive enrollment writes nothing and throws.
    /// </summary>
    Task BackfillAsync(Guid enrollmentId, IReadOnlyList<BackfillSession> sessions);

    /// <summary>
    /// Stores a program finished before the app in one transaction: an enrollment already ended as finished on
    /// <paramref name="endDate"/>, with its sessions crossed as backfilled. Dates outside start..end, or an end after today, throw.
    /// The same program, track, start and finish already finished throws <see cref="DuplicateFinishedProgramException"/>.
    /// </summary>
    Task<EnrollmentEntity> AddFinishedEnrollmentAsync(
        string programId, int revision, string trackId, DateOnly startDate, DateOnly endDate, IReadOnlyList<BackfillSession> sessions);

    Task UncrossSessionAsync(Guid enrollmentId, int dayIndex, int sessionIndex);

    Task<IReadOnlySet<(int Day, int Session)>> GetCompletedSessionsAsync(Guid enrollmentId);

    Task<IReadOnlyList<CompletedSession>> GetCompletionsAsync(Guid enrollmentId);

    Task<IReadOnlyList<ScheduleShift>> GetShiftsAsync(Guid enrollmentId);

    /// <summary>Shifts the schedule by 1 to 30 days; a day that is already crossed never moves.</summary>
    Task ShiftScheduleAsync(Guid enrollmentId, DateOnly fromDate, int days, int dayCount, IReadOnlyList<ScheduleBreak>? breaks = null);

    /// <summary>
    /// Deletes an ended enrollment with everything recorded in it (bonus workouts stay). Throws <see cref="InvalidOperationException"/>
    /// while it is active.
    /// </summary>
    Task RemoveEndedEnrollmentAsync(Guid enrollmentId);

    /// <summary>Takes the latest shift back. Throws <see cref="InvalidOperationException"/> when that isn't <paramref name="shift"/> any more.</summary>
    Task RemoveLatestShiftAsync(Guid enrollmentId, ScheduleShift shift);

    Task<BonusWorkoutEntity> LogBonusAsync(string? workoutId, string title, DateOnly date, int? durationMinutes);

    Task<IReadOnlyList<BonusWorkoutEntity>> GetBonusWorkoutsAsync(DateOnly from, DateOnly to);

    Task RemoveBonusAsync(Guid id);
}
