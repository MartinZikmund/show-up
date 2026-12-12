using ShowUp.Core.Tracking;
using SQLite;

namespace ShowUp.Core.Storage;

public enum EnrollmentEndReason
{
    Finished,
    Abandoned,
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

    [Ignore]
    public DateOnly StartDate
    {
        get => DateOnly.FromDayNumber(StartDayNumber);
        set => StartDayNumber = value.DayNumber;
    }
}
