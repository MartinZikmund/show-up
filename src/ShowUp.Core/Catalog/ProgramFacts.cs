using System.Text.RegularExpressions;

namespace ShowUp.Core.Catalog;

/// <summary>What a program's tile says about its schedule. Optional sessions don't count, as everywhere else.</summary>
public static partial class ProgramFacts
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

    /// <summary>
    /// The type of a schedule: 60 % of its sessions have to agree, else it is mixed. Running is cardio whose workout name
    /// says so: a new catalog field would make installed apps, which refuse unknown ones, reject every workout.
    /// </summary>
    public static ProgramType Type(IReadOnlyList<ScheduleDay> days, IReadOnlyDictionary<string, Workout> workouts)
    {
        var sessions = days.SelectMany(day => Training(day, workouts)).ToList();
        return Dominates(w => w.Kind == WorkoutKind.Cardio && RunName().IsMatch(w.Name)) ? ProgramType.Running
            : Dominates(w => w.Kind == WorkoutKind.Strength) ? ProgramType.Strength
            : Dominates(w => w.Kind == WorkoutKind.Cardio) ? ProgramType.Cardio
            : ProgramType.Mixed;

        bool Dominates(Func<Workout, bool> matches) =>
            sessions.Count > 0 && sessions.Count(w => w is not null && matches(w)) * 5 >= sessions.Count * 3;
    }

    // "Run 3 mi", "10K race", "5K test", "8 x 400 m"
    [GeneratedRegex(@"\b(run|race)\b|\b\d+K\b|\b\d+ x \d+ m\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RunName();

    // A workout the catalog doesn't know is null and still counts as training.
    private static List<Workout?> Training(ScheduleDay day, IReadOnlyDictionary<string, Workout> workouts) =>
        [.. day.Sessions.Where(s => !s.Optional).Select(s => workouts.GetValueOrDefault(s.WorkoutId)).Where(w => w?.Kind != WorkoutKind.Rest)];
}
