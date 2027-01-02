using ShowUp.Core.Catalog;
using ShowUp.Core.Storage;

namespace ShowUp.Core.Tracking;

public sealed partial record ActiveEnrollment(EnrollmentEntity Enrollment, WorkoutProgram Program, ProgramTrack Track, EnrollmentCalendar Calendar)
{
    public Guid Id => Enrollment.Id;
}

/// <summary>A program the third strike ended, with the days and strikes that ended it, for the "Struck out" moment.</summary>
public sealed record StruckOutProgram(ActiveEnrollment Program, IReadOnlyList<DayStatus> Statuses, StrikeTally Strikes);

/// <summary>A write to an enrollment that is read-only because Pro lapsed and it isn't the primary one.</summary>
public sealed class EnrollmentReadOnlyException(Guid enrollmentId)
    : InvalidOperationException($"Enrollment {enrollmentId} is read-only until Pro is back.")
{
    public Guid EnrollmentId { get; } = enrollmentId;
}

/// <summary>
/// The active enrollments, each with its program at the pinned revision. The only path that crosses,
/// uncrosses or shifts, so the day's date always comes from the enrollment's calendar. Free runs one
/// program; Pro runs several, and a lapse leaves all but the primary one read-only.
/// </summary>
public interface IActiveEnrollmentService
{
    /// <summary>Drops cached reads after the stored data changed behind the service's back (a sync pull, a catalog update).</summary>
    void Invalidate();

    /// <summary>Every active enrollment, newest first.</summary>
    Task<IReadOnlyList<ActiveEnrollment>> GetAllAsync();

    /// <summary>Every enrollment ever started (<c>Enrollment.EndedAt</c> tells ended ones apart): active first (newest first), then ended ones by when they ended (newest first).</summary>
    Task<IReadOnlyList<ActiveEnrollment>> GetHistoryAsync();

    /// <summary>What was crossed in an enrollment, active or ended.</summary>
    Task<IReadOnlyList<CompletedSession>> GetHistoryCompletionsAsync(Guid enrollmentId);

    /// <summary>The one Calendar and Results show: the stored selection while it's active, else the newest.</summary>
    Task<ActiveEnrollment?> GetSelectedAsync();

    /// <summary>Null when it isn't active (ended, or never was).</summary>
    Task<ActiveEnrollment?> GetAsync(Guid enrollmentId);

    /// <summary>This device's stored selection (may name an ended enrollment).</summary>
    Guid? SelectedEnrollmentId { get; }

    /// <summary>Persists the selection on this device (not synced) and sends a <c>TrackingChangedMessage</c>.</summary>
    Task SelectAsync(Guid enrollmentId);

    /// <summary>The one a lapsed user keeps: the stored choice while it's active, else the most recently started.</summary>
    Task<ActiveEnrollment?> GetPrimaryAsync();

    /// <summary>Whether the stored primary choice names an active enrollment.</summary>
    Task<bool> HasPrimaryChoiceAsync();

    Task SetPrimaryAsync(Guid enrollmentId);

    /// <summary>Not Pro, more programs than Free allows, and not the primary one: no crossing, uncrossing, shifting or journal edits.</summary>
    bool IsReadOnly(ActiveEnrollment enrollment);

    Task<IReadOnlyList<CompletedSession>> GetCompletionsAsync(Guid enrollmentId);

    /// <summary>Bonus workouts logged within the enrollment's calendar.</summary>
    Task<IReadOnlyList<BonusWorkoutEntity>> GetBonusWorkoutsAsync(Guid enrollmentId);

    /// <summary>Starts a program alongside the active ones and selects it. Free with an active program throws: use <see cref="ReplaceAsync"/>.</summary>
    /// <param name="mode">Strict with a start before today governs from today (<see cref="ModeTimeline.Starting"/>).</param>
    /// <param name="strikes">Three strikes, counted from today (docs/three-strikes.md).</param>
    Task<ActiveEnrollment> EnrollAsync(
        WorkoutProgram program, ProgramTrack track, DateOnly startDate, TrackingMode mode = TrackingMode.Lenient, bool strikes = false);

    /// <summary>
    /// Ends <paramref name="enrollmentId"/> and starts a new one atomically: a failed start leaves the old one active.
    /// The new one is selected, and becomes primary if the old one was. A read-only enrollment throws <see cref="EnrollmentReadOnlyException"/>.
    /// </summary>
    Task<ActiveEnrollment> ReplaceAsync(
        Guid enrollmentId,
        EnrollmentEndReason reason,
        WorkoutProgram program,
        ProgramTrack track,
        DateOnly startDate,
        TrackingMode mode = TrackingMode.Lenient,
        bool strikes = false);

    Task EndAsync(Guid enrollmentId, EnrollmentEndReason reason);

    /// <summary>
    /// Marks the first <paramref name="days"/> days as done before the app, in one write: every required session crossed as
    /// backfilled on its scheduled date (optional ones stay empty). No cross moment, no milestone. Strict throws: it never offers this.
    /// </summary>
    Task CatchUpAsync(Guid enrollmentId, int days);

    /// <summary>
    /// Records a program finished before the app: an enrollment already ended as finished on <paramref name="endDate"/>, every
    /// required session crossed as backfilled on start + day, clamped to the end. Never selected, never counts as running.
    /// </summary>
    /// <returns>The new enrollment's id.</returns>
    Task<Guid> AddFinishedAsync(WorkoutProgram program, ProgramTrack track, DateOnly startDate, DateOnly endDate);

    /// <summary>Ends the enrollment as finished, but only once every required session is crossed. Works on a read-only enrollment too.</summary>
    /// <returns>False, with nothing changed, while a day is still open.</returns>
    Task<bool> FinishAsync(Guid enrollmentId);

    /// <summary>Switches strict or lenient from today on; earlier days keep the mode they had. A read-only enrollment throws.</summary>
    Task SetModeAsync(Guid enrollmentId, TrackingMode mode);

    /// <summary>
    /// Three strikes on from today, or off. Off throws <see cref="InvalidOperationException"/> once there's a strike: it isn't a
    /// way out. A read-only enrollment throws.
    /// </summary>
    Task SetStrikesAsync(Guid enrollmentId, bool on);

    /// <summary>
    /// Keeps three strikes true to the crosses (docs/three-strikes.md), idempotently:
    /// <list type="bullet">
    /// <item>ends an active program with three strikes as <see cref="EnrollmentEndReason.Failed"/>, but with sync on only once
    /// a sync pass that started after the third strike's cut-off has finished (another device may hold the cross);</item>
    /// <item>reopens a struck-out one whose crosses now show fewer than three strikes, unless it was started again;</item>
    /// <item>pauses strikes while a program is read-only (Pro lapsed) and resumes them once it isn't;</item>
    /// <item>ends again a program revived after it was started again.</item>
    /// </list>
    /// </summary>
    /// <returns>The ones this call struck out.</returns>
    Task<IReadOnlyList<Guid>> StrikeOutAsync();

    /// <summary>The strike count once this session is uncrossed, when that adds a strike; 0 when it doesn't or strikes are off.</summary>
    Task<int> StrikesAfterUncrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex);

    /// <summary>
    /// The newest struck-out program whose moment no device has dealt with yet (the marker syncs) and that wasn't started
    /// again. Null when there's none. Doesn't mark it: <see cref="MarkStruckOutShownAsync"/> does, once it's dismissed.
    /// </summary>
    Task<StruckOutProgram?> GetStruckOutAsync();

    /// <summary>The struck-out moment was dismissed, or Start again was taken (which wins over a dismissal).</summary>
    Task MarkStruckOutShownAsync(Guid failedEnrollmentId, bool startedAgain);

    /// <summary>
    /// Starts a struck-out program again from day 1 today, same track, mode and three strikes, and selects it. Starting the same
    /// one again twice (two devices) gives one enrollment. Free with another program running throws.
    /// </summary>
    Task<ActiveEnrollment> StartAgainAsync(Guid failedEnrollmentId);

    /// <summary>A day the mode won't let be crossed (future, or a closed strict day) throws <see cref="InvalidOperationException"/>.</summary>
    /// <param name="inkJson">The drawn cross (<c>InkCodec</c> JSON), or null for the marker X.</param>
    /// <param name="completionId">The new completion's id, generated up front so the cross moment can use its seed.</param>
    Task CrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex, string? inkJson = null, Guid? completionId = null);

    Task UncrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex);

    /// <summary>Pushes the schedule back from <paramref name="fromDate"/>; crossed days never move. Strict with a missed day behind today throws.</summary>
    Task ShiftAsync(Guid enrollmentId, DateOnly fromDate, int days);

    /// <summary>
    /// Deletes an ended program with its crosses, notes and results, on every synced device. Throws <see cref="InvalidOperationException"/>
    /// while it runs; does nothing when it's already gone.
    /// </summary>
    Task RemoveFromHistoryAsync(Guid enrollmentId);

    /// <summary>
    /// Takes the latest shift back. Throws <see cref="InvalidOperationException"/> when it isn't <paramref name="shift"/> any more
    /// or <see cref="TrackingRules.CanRemoveLatestShift"/> says no.
    /// </summary>
    Task RemoveLatestShiftAsync(Guid enrollmentId, ScheduleShift shift);

    /// <summary>What a break could cover now; null during one, or when no running program has anything left to hold back.</summary>
    Task<BreakOffer?> GetBreakOfferAsync();

    /// <summary>
    /// Holds every running program back from <paramref name="from"/> to <paramref name="until"/> (null: until
    /// <see cref="EndBreakAsync"/>), each only after its last crossed day.
    /// </summary>
    Task<BreakUndo> TakeBreakAsync(DateOnly from, DateOnly? until);

    /// <summary>
    /// What a break could still excuse on a struck-out program, for someone who was sick or away without saying so. Null when
    /// even the longest one leaves three strikes, when it was started again, or when it can't run next to what's running now.
    /// </summary>
    Task<BreakOffer?> GetStruckOutBreakOfferAsync(Guid failedEnrollmentId);

    /// <summary>
    /// Takes that break, for every running program too, and the struck-out one goes on with the strikes that are left. Can't be
    /// undone: the strikes would be gone. Throws <see cref="InvalidOperationException"/> when three stay.
    /// </summary>
    Task KeepStruckOutAsync(Guid failedEnrollmentId, DateOnly from, DateOnly? until);

    /// <summary>The user is back: the programs go on today.</summary>
    Task EndBreakAsync();

    /// <summary>Takes a break back right after it was taken. Throws <see cref="InvalidOperationException"/> once anything was crossed or changed.</summary>
    Task UndoBreakAsync(BreakUndo undo);

    /// <summary>Nothing was crossed and no break changed since it was taken.</summary>
    Task<bool> CanUndoBreakAsync(BreakUndo undo);

    /// <summary>Bonus workouts on any day in the range, with or without an enrollment.</summary>
    Task<IReadOnlyList<BonusWorkoutEntity>> GetBonusWorkoutsAsync(DateOnly from, DateOnly to);

    /// <summary>Logs a workout outside the program; works with no enrollment. Future days and blank titles throw <see cref="ArgumentException"/>.</summary>
    Task<BonusWorkoutEntity> LogBonusAsync(string? workoutId, string title, DateOnly date, int? durationMinutes);

    Task RemoveBonusAsync(Guid id);
}
