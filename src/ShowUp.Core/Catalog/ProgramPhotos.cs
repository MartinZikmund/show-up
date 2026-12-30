namespace ShowUp.Core.Catalog;

/// <summary>Which bundled photo a program wears: its own, or one that fits what it mostly trains.</summary>
public static class ProgramPhotos
{
    private const string Fallback = "ropes";

    // Runners run, and neighbours in the grid don't share a photo
    private static readonly Dictionary<string, string> _own = new()
    {
        ["10-rounds"] = "ring",
        ["21-day-fix"] = "back",
        ["21-day-fix-extreme"] = "jump",
        ["21-day-fix-real-time"] = "barbell",
        ["22-minute-hard-corps"] = "pushup",
        ["4-weeks-for-every-body"] = "headphones",
        ["80-day-obsession"] = "handstand",
        ["body-beast"] = "back",
        ["core-de-force"] = "kick",
        ["couch-to-5k"] = "run",
        ["epic-endgame"] = "headphones",
        ["epic-heat"] = "back",
        ["epic-iii"] = "ropes",
        ["higdon-intermediate-10k"] = "run",
        ["higdon-intermediate-5k"] = "run",
        ["higdon-novice-1-half-marathon"] = "steps",
        ["higdon-novice-1-marathon"] = "steps",
        ["higdon-novice-10k"] = "run",
        ["higdon-novice-5k"] = "run",
        ["insanity-asylum-vol-1"] = "handstand",
        ["insanity-asylum-vol-2"] = "kick",
        ["insanity-max-30"] = "ropes",
        ["insanity-unhinged"] = "pushup",
        ["morning-meltdown-100"] = "steps",
        ["p90x"] = "headphones",
        ["p90x2"] = "handstand",
        ["p90x3"] = "back",
        ["piyo"] = "yoga",
        ["seven-minute-workout-30"] = "pushup",
        ["shaun-week"] = "headphones",
        ["shift-shop"] = "handstand",
        ["transform-20"] = "steps",
    };

    public static IReadOnlyList<string> Keys { get; } =
        ["ropes", "headphones", "kick", "yoga", "run", "back", "barbell", "steps", "pushup", "jump", "ring", "handstand"];

    public static string PathOf(string key) => $"Assets/Photos/{key}.jpg";

    public static string For(WorkoutProgram program, IReadOnlyDictionary<string, Workout> workouts) =>
        _own.TryGetValue(program.Id, out var own) ? own : ForKinds(Kinds(program, workouts));

    /// <summary>The photo for a schedule's sessions, in order. Null is a workout the catalog doesn't know.</summary>
    public static string ForKinds(IEnumerable<WorkoutKind?> kinds) => MainKind(kinds) switch
    {
        WorkoutKind.Cardio => "jump",
        WorkoutKind.Strength => "barbell",
        WorkoutKind.Yoga or WorkoutKind.Stretch => "yoga",
        WorkoutKind.Abs => "pushup",
        _ => Fallback,
    };

    private static IEnumerable<WorkoutKind?> Kinds(WorkoutProgram program, IReadOnlyDictionary<string, Workout> workouts) =>
        (program.Tracks.Select(t => t.Days).OrderByDescending(d => d.Count).FirstOrDefault() ?? [])
            .SelectMany(d => d.Sessions)
            .Where(s => !s.Optional)
            .Select(s => workouts.GetValueOrDefault(s.WorkoutId)?.Kind);

    // The sort keeps the order of equals, so a tie goes to the kind that comes first in the schedule.
    private static WorkoutKind? MainKind(IEnumerable<WorkoutKind?> kinds) =>
        kinds.Where(k => k is not (null or WorkoutKind.Rest or WorkoutKind.Recovery))
            .GroupBy(k => k)
            .OrderByDescending(g => g.Count())
            .FirstOrDefault()?.Key;
}
