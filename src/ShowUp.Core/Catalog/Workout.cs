using System.Text.Json.Serialization;

namespace ShowUp.Core.Catalog;

public sealed partial record Workout(
    string Id,
    string Name,
    int? DurationMinutes,
    WorkoutKind Kind,
    string? Family,
    IReadOnlyList<WorkoutMetric>? Metrics = null,
    string? StreamUrl = null)
{
    [JsonIgnore]
    public bool HasMetrics => Metrics is { Count: > 0 };
}

/// <param name="StreamUrl">This day's own video, for programs that film the same workout anew each week.</param>
public sealed record ScheduledSession(
    string WorkoutId,
    IReadOnlyList<string>? Alternates = null,
    bool Optional = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? StreamUrl = null)
{
    /// <summary>Where to watch this session: its own video, else the workout's.</summary>
    public string? StreamUrlOr(Workout? workout) => StreamUrl ?? workout?.StreamUrl;
}

public sealed record ScheduleDay(IReadOnlyList<ScheduledSession> Sessions)
{
    public bool IsRestDay(IReadOnlyDictionary<string, Workout> workouts) =>
        Sessions.All(s => workouts.TryGetValue(s.WorkoutId, out var w) && w.Kind == WorkoutKind.Rest);
}

public sealed record ScheduleWeek(IReadOnlyList<ScheduleDay> Days);
