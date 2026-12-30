using AwesomeAssertions;
using ShowUp.Core.Catalog;
using ShowUp.Core.Tests.Packaging;

namespace ShowUp.Core.Tests.Catalog;

[TestClass]
public sealed class ProgramPhotosTests
{
    [TestMethod]
    [DataRow("insanity-max-30", "ropes")]
    [DataRow("couch-to-5k", "run")]
    [DataRow("p90x", "headphones")]
    [DataRow("piyo", "yoga")]
    public void For_KnownProgram_UsesItsOwnPhoto(string id, string expected) =>
        ProgramPhotos.For(Program(id, []), Workouts()).Should().Be(expected);

    [TestMethod]
    [DataRow(WorkoutKind.Cardio, "jump")]
    [DataRow(WorkoutKind.Strength, "barbell")]
    [DataRow(WorkoutKind.Yoga, "yoga")]
    [DataRow(WorkoutKind.Stretch, "yoga")]
    [DataRow(WorkoutKind.Abs, "pushup")]
    [DataRow(WorkoutKind.Mixed, "ropes")]
    [DataRow(WorkoutKind.FitTest, "ropes")]
    public void For_UnknownProgram_UsesItsMainKind(WorkoutKind kind, string expected) =>
        ProgramPhotos.For(Program("mine", [kind]), Workouts()).Should().Be(expected);

    [TestMethod]
    public void For_MostlyRest_IgnoresRestAndRecovery() =>
        ProgramPhotos.For(Program("mine", [WorkoutKind.Rest, WorkoutKind.Rest, WorkoutKind.Recovery, WorkoutKind.Recovery, WorkoutKind.Abs]), Workouts())
            .Should().Be("pushup");

    [TestMethod]
    public void For_Tie_UsesTheKindThatComesFirst() =>
        ProgramPhotos.For(Program("mine", [WorkoutKind.Yoga, WorkoutKind.Cardio, WorkoutKind.Cardio, WorkoutKind.Yoga]), Workouts())
            .Should().Be("yoga");

    [TestMethod]
    public void For_NoWorkouts_IsRopes() =>
        ProgramPhotos.For(Program("mine", []), Workouts()).Should().Be("ropes");

    [TestMethod]
    public void For_WorkoutMissingFromTheCatalog_IsRopes() =>
        ProgramPhotos.For(Program("mine", [WorkoutKind.Cardio]), new Dictionary<string, Workout>()).Should().Be("ropes");

    [TestMethod]
    public void For_EveryCatalogProgram_IsAKnownKey()
    {
        var catalog = CatalogFolderTests.LoadCatalog(CatalogFolderTests.FindCatalogDir());
        var workouts = catalog.Workouts.ToDictionary(w => w.Id);

        foreach (var program in catalog.Programs)
        {
            ProgramPhotos.Keys.Should().Contain(ProgramPhotos.For(program, workouts), program.Id);
        }
    }

    [TestMethod]
    public void For_EveryRunningPlan_ShowsARunner()
    {
        var catalog = CatalogFolderTests.LoadCatalog(CatalogFolderTests.FindCatalogDir());

        catalog.Programs.Where(p => p.Publisher is "Hal Higdon" or "NHS")
            .Should().OnlyContain(p => new[] { "run", "steps" }.Contains(ProgramPhotos.For(p, new Dictionary<string, Workout>())));
    }

    [TestMethod]
    public void Photos_EveryKey_HasAFileOfAtMost80KB()
    {
        var files = new DirectoryInfo(Path.Combine(RepoPaths.Root, "src", "ShowUp", "Assets", "Photos")).GetFiles("*.jpg");

        files.Should().OnlyContain(f => f.Length <= 80_000);
        files.Select(f => $"Assets/Photos/{f.Name}").Should().BeEquivalentTo(ProgramPhotos.Keys.Select(ProgramPhotos.PathOf));
    }

    private static Dictionary<string, Workout> Workouts() =>
        Enum.GetValues<WorkoutKind>().ToDictionary(k => k.ToString(), k => new Workout(k.ToString(), k.ToString(), 30, k, null));

    private static WorkoutProgram Program(string id, WorkoutKind[] kinds) => new(
        id, 1, id, "Family", "", null, "#C8102E", VerificationLevel.Custom, [], new(2026, 12, 30),
        [new("main", "Main", [new("Phase 1", [new([.. kinds.Select(k => new ScheduleDay([new(k.ToString())]))])])])]);
}
