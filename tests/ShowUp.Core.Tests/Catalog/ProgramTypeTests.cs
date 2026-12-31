using AwesomeAssertions;
using ShowUp.Core.Catalog;

namespace ShowUp.Core.Tests.Catalog;

[TestClass]
public sealed class ProgramTypeTests
{
    private static readonly Dictionary<string, Workout> _workouts = new Workout[]
    {
        new("lift", "Upper Lift", 30, WorkoutKind.Strength, null),
        new("hiit", "Sweat Intervals", 30, WorkoutKind.Cardio, null),
        new("run", "Run 3 mi", null, WorkoutKind.Cardio, null),
        new("tempo", "Tempo run 30 min", 30, WorkoutKind.Cardio, null),
        new("laps", "5 x 400 m", null, WorkoutKind.Cardio, null),
        new("race", "10K race", null, WorkoutKind.Cardio, null),
        new("test", "5K test", null, WorkoutKind.Cardio, null),
        new("walk", "Walk 30 min", 30, WorkoutKind.Cardio, null),
        new("crunch", "Crunch time", 10, WorkoutKind.Abs, null),
        new("trunk", "Trunk Run-down", 30, WorkoutKind.Strength, null),
        new("rest", "Rest", null, WorkoutKind.Rest, null),
    }.ToDictionary(w => w.Id);

    [TestMethod]
    [DataRow("lift lift lift hiit hiit", ProgramType.Strength)]
    [DataRow("lift lift hiit hiit hiit", ProgramType.Cardio)]
    [DataRow("lift lift hiit hiit crunch", ProgramType.Mixed)]
    [DataRow("lift lift lift lift lift hiit hiit hiit hiit hiit", ProgramType.Mixed)]
    [DataRow("run tempo laps walk walk", ProgramType.Running)]
    [DataRow("race test run walk walk", ProgramType.Running)]
    [DataRow("run run walk walk walk", ProgramType.Cardio)]
    [DataRow("trunk trunk trunk", ProgramType.Strength)]
    public void Type_SharesOfTheSessions_Decide(string sessions, ProgramType expected) =>
        Type([.. sessions.Split(' ')]).Should().Be(expected);

    [TestMethod]
    public void Type_RestAndOptionalSessions_DoNotCount()
    {
        ScheduleDay[] days =
        [
            new([new("lift"), new("hiit", Optional: true)]),
            new([new("hiit", Optional: true)]),
            new([new("rest")]),
        ];

        ProgramFacts.Type(days, _workouts).Should().Be(ProgramType.Strength);
    }

    [TestMethod]
    public void Type_NothingScheduled_IsMixed() => Type("rest").Should().Be(ProgramType.Mixed);

    private static ProgramType Type(params string[] sessions) =>
        ProgramFacts.Type([.. sessions.Select(id => new ScheduleDay([new ScheduledSession(id)]))], _workouts);
}
