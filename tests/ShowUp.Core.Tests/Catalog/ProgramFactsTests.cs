using AwesomeAssertions;
using ShowUp.Core.Catalog;
using ShowUp.Core.Tests.Tracking;

namespace ShowUp.Core.Tests.Catalog;

[TestClass]
public sealed class ProgramFactsTests
{
    private static readonly Dictionary<string, Workout> _workouts = new List<Workout>(TestCatalog.Workouts)
    {
        new("yoga", "Yoga", 45, WorkoutKind.Yoga, null),
        new("miles", "3 mi run", null, WorkoutKind.Cardio, null),
    }.ToDictionary(w => w.Id);

    [TestMethod]
    public void DayKinds_TellsWorkoutRecoveryAndRestApart()
    {
        ProgramFacts.DayKinds(Days("run", "yoga", "rest", "yoga+run"), _workouts)
            .Should().Equal(ProgramDayKind.Workout, ProgramDayKind.Recovery, ProgramDayKind.Rest, ProgramDayKind.Workout);
    }

    [TestMethod]
    public void DayKinds_OnlyOptionalSessions_IsRest() =>
        ProgramFacts.DayKinds(Days("run?"), _workouts).Should().Equal(ProgramDayKind.Rest);

    [TestMethod]
    public void DayKinds_UnknownWorkout_CountsAsWorkout() =>
        ProgramFacts.DayKinds(Days("gone"), _workouts).Should().Equal(ProgramDayKind.Workout);

    [TestMethod]
    public void AverageMinutes_IsPerTrainingDay_WithoutRestAndOptionalSessions() =>
        ProgramFacts.AverageMinutes(Days("run+abs", "rest", "run", "run+yoga?"), _workouts).Should().Be(35);

    [TestMethod]
    [DataRow(new[] { "run", "miles" }, 30)]
    [DataRow(new[] { "run", "miles", "miles" }, null)]
    [DataRow(new[] { "run+miles" }, null)]
    [DataRow(new[] { "rest" }, null)]
    public void AverageMinutes_NeedsTheLengthOfHalfTheTrainingDays(string[] days, int? expected) =>
        ProgramFacts.AverageMinutes(Days(days), _workouts).Should().Be(expected);

    private static IReadOnlyList<ScheduleDay> Days(params string[] days) => TestCatalog.Program("p", 1, days).Tracks[0].Days;
}
