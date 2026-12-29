namespace ShowUp.Core.Catalog;

public enum ProgramDayKind
{
    Rest,

    /// <summary>Only yoga, stretching or recovery.</summary>
    Recovery,

    Workout,
}

/// <summary>What a program's tile says about its schedule. Optional sessions don't count, as everywhere else.</summary>
public static class ProgramFacts
{
    public static IReadOnlyList<ProgramDayKind> DayKinds(IReadOnlyList<ScheduleDay> days, IReadOnlyDictionary<string, Workout> workouts) =>
        [.. days.Select(day => KindOf(Training(day, workouts)))];

    /// <summary>Average minutes per training day; null when fewer than half of those days have a known length.</summary>
    public static int? AverageMinutes(IReadOnlyList<ScheduleDay> days, IReadOnlyDictionary<string, Workout> workouts)
    {
        var training = days.Select(day => Training(day, workouts)).Where(sessions => sessions.Count > 0).ToList();
        var known = training.Where(sessions => sessions.All(w => w?.DurationMinutes is not null)).ToList();
        return known.Count == 0 || known.Count * 2 < training.Count
            ? null
            : (int)Math.Round(known.Average(sessions => sessions.Sum(w => w!.DurationMinutes!.Value)), MidpointRounding.AwayFromZero);
    }

    // A workout the catalog doesn't know is null and still counts as training.
    private static List<Workout?> Training(ScheduleDay day, IReadOnlyDictionary<string, Workout> workouts) =>
        [.. day.Sessions.Where(s => !s.Optional).Select(s => workouts.GetValueOrDefault(s.WorkoutId)).Where(w => w?.Kind != WorkoutKind.Rest)];

    private static ProgramDayKind KindOf(List<Workout?> training) =>
        training.Count == 0 ? ProgramDayKind.Rest
        : training.All(w => w?.Kind is WorkoutKind.Yoga or WorkoutKind.Stretch or WorkoutKind.Recovery) ? ProgramDayKind.Recovery
        : ProgramDayKind.Workout;
}
