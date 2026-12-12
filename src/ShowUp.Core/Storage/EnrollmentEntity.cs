using ShowUp.Core.Tracking;
using SQLite;

namespace ShowUp.Core.Storage;

public enum EnrollmentEndReason
{
    Finished,
    Abandoned,

    /// <summary>Struck out: the third strike ended it (docs/three-strikes.md). Never counts as finished.</summary>
    Failed,
}

public sealed class EnrollmentEntity : SyncableEntity
{
    public string ProgramId { get; set; } = "";

    public int ProgramRevision { get; set; }

    public string TrackId { get; set; } = "";

    public int StartDayNumber { get; set; }

    public DateTimeOffset? EndedAt { get; set; }

    public EnrollmentEndReason? EndReason { get; set; }

    /// <summary>The mode in effect now (storage v8); earlier periods are in <see cref="ModeHistory"/>.</summary>
    public TrackingMode Mode { get; set; }

    /// <summary>The modes before the current one (<see cref="ModeTimeline.FormatHistory"/>); null when it never changed.</summary>
    public string? ModeHistory { get; set; }

    /// <summary>Three strikes counts missed days from this day on (storage v9); null when it's off.</summary>
    public int? StrikesSinceDayNumber { get; set; }

    /// <summary>
    /// Three strikes switched off (storage v9). <see cref="StrikesSinceDayNumber"/> is kept, so switching it back on counts from
    /// the same day: off and on again is no way to start the count over.
    /// </summary>
    public bool StrikesOff { get; set; }

    /// <summary>Three strikes is on: turned on once and not switched off.</summary>
    [Ignore]
    public bool HasStrikes => StrikesSinceDayNumber is not null && !StrikesOff;

    /// <summary>
    /// Set while the program is read-only (Pro lapsed): strikes are paused from this day, because it can't be crossed. Cleared,
    /// and <see cref="StrikesSinceDayNumber"/> moved to that day, once it can be crossed again (storage v9).
    /// </summary>
    public int? StrikesPausedOnDayNumber { get; set; }

    /// <summary>Day indexes that were strikes before a pause ("3;5"), kept for good; null when none (storage v9).</summary>
    public string? StrikesCarried { get; set; }

    /// <summary>
    /// The culture's first day of the week when the program started (storage v9), so every device agrees on a lenient week's
    /// grace for the streak and for strikes. Null on older programs: the current culture's.
    /// </summary>
    public DayOfWeek? WeekStart { get; set; }

    [Ignore]
    public DateOnly? StrikesPausedOn
    {
        get => StrikesPausedOnDayNumber is { } day ? DateOnly.FromDayNumber(day) : null;
        set => StrikesPausedOnDayNumber = value?.DayNumber;
    }

    [Ignore]
    public DateOnly? StrikesSince
    {
        get => StrikesSinceDayNumber is { } day ? DateOnly.FromDayNumber(day) : null;
        set => StrikesSinceDayNumber = value?.DayNumber;
    }

    [Ignore]
    public DateOnly StartDate
    {
        get => DateOnly.FromDayNumber(StartDayNumber);
        set => StartDayNumber = value.DayNumber;
    }
}
