namespace ShowUp.Core.Tracking;

/// <param name="CompletedAt">When it was crossed; orders a day's completions for a stable marker seed.</param>
/// <param name="Backfilled">Marked in bulk for days done before the app, not crossed live.</param>
/// <param name="OffsetMinutes">The crossing device's UTC offset then; null on rows from before storage v9.</param>
public sealed record CompletedSession(
    int DayIndex,
    int SessionIndex,
    Guid CompletionId,
    DateOnly CompletedOn,
    string? InkJson = null,
    DateTimeOffset CompletedAt = default,
    bool Backfilled = false,
    int? OffsetMinutes = null);

/// <summary>The same program, track, start and finish was already recorded as finished.</summary>
public sealed class DuplicateFinishedProgramException()
    : InvalidOperationException("This finished program is already recorded.");

/// <summary>A session to mark as done in bulk, on the day it was scheduled.</summary>
public readonly record struct BackfillSession(int DayIndex, int SessionIndex, DateOnly Date);
