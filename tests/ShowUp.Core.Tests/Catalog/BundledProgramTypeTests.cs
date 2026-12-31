using AwesomeAssertions;
using ShowUp.Core.Catalog;

namespace ShowUp.Core.Tests.Catalog;

/// <summary>Pins what the Type filter says about every bundled program, so a change of rule or data shows in review.</summary>
[TestClass]
public sealed class BundledProgramTypeTests
{
    [TestMethod]
    public void Type_EveryBundledProgram_IsWhatSomeoneWhoKnowsItExpects()
    {
        var dir = FindCatalogDir();
        var catalog = CatalogParser.Parse(
            1,
            File.ReadAllText(Path.Combine(dir, "workouts.json")),
            Directory.GetFiles(Path.Combine(dir, "programs"), "*.json").Select(File.ReadAllText));

        var types = catalog.Programs.ToDictionary(
            p => p.Id,
            p => ProgramFacts.Type(p.Tracks.Select(t => t.Days).OrderByDescending(d => d.Count).First(), catalog.WorkoutsById));

        types.Should().BeEquivalentTo(new Dictionary<string, ProgramType>
        {
            ["10-rounds"] = ProgramType.Cardio,
            ["21-day-fix"] = ProgramType.Mixed,
            ["21-day-fix-extreme"] = ProgramType.Mixed,
            ["21-day-fix-real-time"] = ProgramType.Mixed,
            ["22-minute-hard-corps"] = ProgramType.Mixed,
            ["4-weeks-for-every-body"] = ProgramType.Strength,
            ["80-day-obsession"] = ProgramType.Strength,
            ["9-week-control-freak"] = ProgramType.Strength,
            ["body-beast"] = ProgramType.Strength,
            ["core-de-force"] = ProgramType.Mixed,
            ["couch-to-5k"] = ProgramType.Running,
            ["epic-endgame"] = ProgramType.Strength,
            ["epic-heat"] = ProgramType.Strength,
            ["epic-i"] = ProgramType.Strength,
            ["epic-iii"] = ProgramType.Strength,
            ["higdon-intermediate-10k"] = ProgramType.Running,
            ["higdon-intermediate-5k"] = ProgramType.Running,
            ["higdon-novice-1-half-marathon"] = ProgramType.Running,
            ["higdon-novice-1-marathon"] = ProgramType.Running,
            ["higdon-novice-10k"] = ProgramType.Running,
            ["higdon-novice-5k"] = ProgramType.Running,
            ["hip-hop-abs"] = ProgramType.Mixed,
            ["insanity"] = ProgramType.Cardio,
            ["insanity-asylum-vol-1"] = ProgramType.Mixed,
            ["insanity-asylum-vol-2"] = ProgramType.Mixed,
            ["insanity-max-30"] = ProgramType.Cardio,
            ["insanity-unhinged"] = ProgramType.Mixed,
            ["liift4"] = ProgramType.Mixed,
            ["morning-meltdown-100"] = ProgramType.Mixed,
            ["p90x"] = ProgramType.Mixed,
            ["p90x2"] = ProgramType.Mixed,
            ["p90x3"] = ProgramType.Mixed,
            ["piyo"] = ProgramType.Mixed,
            ["seven-minute-workout-30"] = ProgramType.Mixed,
            ["shaun-week"] = ProgramType.Mixed,
            ["shift-shop"] = ProgramType.Mixed,
            ["squat-challenge-30"] = ProgramType.Strength,
            ["t25"] = ProgramType.Mixed,
            ["transform-20"] = ProgramType.Mixed,
        });
    }

    private static string FindCatalogDir()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "catalog", "workouts.json")))
        {
            dir = dir.Parent;
        }

        return dir is null ? throw new DirectoryNotFoundException("catalog/ not found.") : Path.Combine(dir.FullName, "catalog");
    }
}
