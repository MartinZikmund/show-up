using SQLite;

namespace ShowUp.Core.Storage;

public sealed class CompletionEntity : SyncableEntity
{
    [Indexed(Name = "IX_Completion_Session", Order = 1)]
    public Guid EnrollmentId { get; set; }

    [Indexed(Name = "IX_Completion_Session", Order = 2)]
    public int DayIndex { get; set; }

    [Indexed(Name = "IX_Completion_Session", Order = 3)]
    public int SessionIndex { get; set; }

    public int CompletedOnDayNumber { get; set; }

    public DateTimeOffset CompletedAt { get; set; }

    /// <summary>The user's strokes (<c>InkCodec</c> JSON) when crossed by drawing; null for the marker X.</summary>
    public string? InkJson { get; set; }

    /// <summary>Marked in bulk for days done before the app (no ink, no cross moment, no milestone).</summary>
    public bool Backfilled { get; set; }

    /// <summary>
    /// The crossing device's UTC offset when it crossed (storage v9), so "crossed in time" for three strikes is judged on that
    /// device's wall clock, wherever the strikes are counted. Null on older rows.
    /// </summary>
    public int? CompletedOffsetMinutes { get; set; }

    [Ignore]
    public DateOnly CompletedOn
    {
        get => DateOnly.FromDayNumber(CompletedOnDayNumber);
        set => CompletedOnDayNumber = value.DayNumber;
    }
}
