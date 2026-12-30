namespace ShowUp.Core.Catalog;

/// <summary>What a program's tile says about its schedule. Optional sessions don't count, as everywhere else.</summary>
public static class ProgramFacts
{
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
}
