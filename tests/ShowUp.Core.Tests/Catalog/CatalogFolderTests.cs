using AwesomeAssertions;
using ShowUp.Core.Catalog;

namespace ShowUp.Core.Tests.Catalog;

[TestClass]
public class CatalogFolderTests
{
    [TestMethod]
    public void CatalogFolder_AllFiles_AreValid()
    {
        var catalogDir = FindCatalogDir();
        var programs = Directory.GetFiles(Path.Combine(catalogDir, "programs"), "*.json").Select(File.ReadAllText);

        var catalog = CatalogParser.Parse(1, File.ReadAllText(Path.Combine(catalogDir, "workouts.json")), programs);

        CatalogValidator.Validate(catalog).Should().BeEmpty();
    }

    [TestMethod]
    public void CatalogIndex_MatchesProgramFiles()
    {
        var catalogDir = FindCatalogDir();
        var indexed = CatalogParser.ParseProgramIndex(File.ReadAllText(Path.Combine(catalogDir, "index.json")));
        var files = Directory.GetFiles(Path.Combine(catalogDir, "programs"), "*.json").Select(Path.GetFileName).Order(StringComparer.Ordinal);

        indexed.Should().Equal(files);
    }

    [TestMethod]
    public void CatalogFolder_FitTestsAndMaxOut_HaveVerifiedMetrics()
    {
        var workouts = CatalogParser.ParseWorkouts(File.ReadAllText(Path.Combine(FindCatalogDir(), "workouts.json"))).ToDictionary(w => w.Id);

        workouts["insanity-fit-test"].Metrics.Should().HaveCount(8).And.OnlyContain(m => m.Unit == MetricUnit.Reps);
        workouts.Values.Where(w => w.Family == "Insanity MAX:30" && w.HasMetrics).Should().HaveCount(10)
            .And.OnlyContain(w => w.Metrics!.Single().Unit == MetricUnit.Duration);
        workouts["insanity-asylum-2-championship-fit-test"].Metrics.Should().ContainSingle().Which.Unit.Should().Be(MetricUnit.Count);
        workouts["insanity-unhinged-fit-test"].Metrics!.Count(m => m.Unit == MetricUnit.Weight).Should().Be(2);
    }

    [TestMethod]
    public void WorkoutIds_AreAppendOnly_MatchTheLockFile()
    {
        var dir = FindCatalogDir();
        var current = CatalogParser.ParseWorkouts(File.ReadAllText(Path.Combine(dir, "workouts.json"))).Select(w => w.Id).ToHashSet();
        var locked = File.ReadAllLines(Path.Combine(dir, "workout-ids.lock")).Select(l => l.Trim()).Where(l => l.Length > 0).ToHashSet();

        locked.Except(current).Should().BeEmpty("workout ids are never removed or renamed: custom programs and enrollments pin them");
        current.Except(locked).Should().BeEmpty("append new workout ids to catalog/workout-ids.lock (keep it sorted)");
    }

    [TestMethod]
    public void WorkoutIdsLock_IsSortedAndUnique()
    {
        var lines = File.ReadAllLines(Path.Combine(FindCatalogDir(), "workout-ids.lock")).Where(l => l.Trim().Length > 0).ToList();

        lines.Should().BeInAscendingOrder(StringComparer.Ordinal).And.OnlyHaveUniqueItems();
    }

    [TestMethod]
    public void EveryProgram_HasABundledHeroThatExists()
    {
        var catalogDir = FindCatalogDir();
        var catalog = LoadCatalog(catalogDir);

        foreach (var program in catalog.Programs)
        {
            program.HeroImage.Should().Be($"Assets/heroes/{program.Id}.jpg", $"{program.Id} needs hero art");
            File.Exists(Path.Combine(catalogDir, "heroes", $"{program.Id}.jpg")).Should().BeTrue($"catalog/heroes/{program.Id}.jpg must exist");
        }
    }

    [TestMethod]
    public void EveryProgram_NamesItsPublisher()
    {
        LoadCatalog(FindCatalogDir()).Programs.Should().OnlyContain(p => !string.IsNullOrWhiteSpace(p.Publisher));
    }

    [TestMethod]
    public void EveryProgramLink_IsRecordedInTheVerificationLog()
    {
        var catalogDir = FindCatalogDir();
        var log = File.ReadAllText(Path.Combine(catalogDir, "VERIFICATION.md"));

        foreach (var url in LoadCatalog(catalogDir).Programs.Where(p => p.Links is not null).SelectMany(p => p.Links!.All))
        {
            log.Should().Contain(url, $"{url} must be listed in the Links section of catalog/VERIFICATION.md with its check");
        }
    }

    [TestMethod]
    public void WorkoutStreamUrls_AreUniqueAndDocumentedInTheVerificationLog()
    {
        var catalogDir = FindCatalogDir();
        var log = File.ReadAllText(Path.Combine(catalogDir, "VERIFICATION.md"));
        var linked = LoadCatalog(catalogDir).Workouts.Where(w => w.StreamUrl is not null).ToList();

        linked.Should().NotBeEmpty();
        linked.Select(w => w.StreamUrl).Should().OnlyHaveUniqueItems();
        log.Should().Contain("### Workout links", "workout stream links need their check recorded");
    }

    [TestMethod]
    public void BodiSessions_AllOfferAStream_ExceptTheKnownGaps()
    {
        // BODi has no video for these, and doesn't say which day's video the Doubles track repeats.
        string[] noVideo = ["p90x3-fit-test", "22-minute-hard-corps-pt-fit-test"];
        var catalog = LoadCatalog(FindCatalogDir());

        var missing =
            from program in catalog.Programs
            where program.Publisher == "BODi"
            from track in program.Tracks
            where (program.Id, track.Id) != ("21-day-fix-real-time", "doubles")
            from session in track.Days.SelectMany(d => d.Sessions)
            let workout = catalog.WorkoutsById[session.WorkoutId]
            where workout.Kind != WorkoutKind.Rest && !noVideo.Contains(workout.Id) && session.StreamUrlOr(workout) is null
            select $"{program.Id}/{track.Id}: {workout.Id}";

        missing.Distinct().Should().BeEmpty();
    }

    [TestMethod]
    public void BodiWorkouts_AllHaveALength_ExceptWhereTheVideosDifferTooMuch()
    {
        // The video changes from week to week, and the lengths are more than five minutes apart.
        string[] varies =
        [
            "10-rounds-lift-lower-body", "10-rounds-lift-upper-body", "9-week-control-freak-total-body-tone", "80-day-obsession-aaa",
            "80-day-obsession-booty", "80-day-obsession-cardio-core", "80-day-obsession-cardio-flow", "80-day-obsession-legs",
            "transform-20-balanced",
        ];
        var catalog = LoadCatalog(FindCatalogDir());

        var missing =
            from program in catalog.Programs
            where program.Publisher == "BODi"
            from session in program.Tracks.SelectMany(t => t.Days).SelectMany(d => d.Sessions)
            let workout = catalog.WorkoutsById[session.WorkoutId]
            where workout.Kind is not (WorkoutKind.Rest or WorkoutKind.FitTest) && workout.DurationMinutes is null
            select workout.Id;

        missing.Distinct().Should().BeEquivalentTo(varies);
    }

    [TestMethod]
    [DataRow("insanity-cardio-abs", 18)]
    [DataRow("insanity-cardio-recovery", 34)]
    [DataRow("insanity-fit-test", 27)]
    [DataRow("insanity-plyometric-cardio-circuit", 43)]
    public void OlderInsanityLengths_MatchTheVideo(string workoutId, int minutes)
    {
        LoadCatalog(FindCatalogDir()).WorkoutsById[workoutId].DurationMinutes.Should().Be(minutes);
    }

    [TestMethod]
    [DataRow("t25", "gamma", 28, 0)]
    [DataRow("t25", "gamma-hybrid", 28, 4)]
    [DataRow("core-de-force", "deluxe", 30, 0)]
    [DataRow("piyo", "classic", 56, 0)]
    [DataRow("piyo", "strength", 56, 0)]
    [DataRow("piyo", "p90x3-hybrid", 56, 0)]
    [DataRow("piyo", "t25-hybrid", 56, 0)]
    [DataRow("shift-shop", "main", 28, 0)]
    [DataRow("shift-shop", "hybrid", 21, 0)]
    [DataRow("22-minute-hard-corps", "main", 56, 24)]
    [DataRow("22-minute-hard-corps", "hell-week", 7, 0)]
    [DataRow("4-weeks-for-every-body", "main", 28, 0)]
    [DataRow("transform-20", "main", 42, 0)]
    [DataRow("morning-meltdown-100", "100-day", 100, 0)]
    [DataRow("morning-meltdown-100", "100-day-doubles", 100, 0)]
    [DataRow("morning-meltdown-100", "60-day-doubles", 60, 0)]
    public void Tracks_HaveTheCalendarsDaysAndOptionalSessions(string programId, string trackId, int days, int optional)
    {
        var program = LoadCatalog(FindCatalogDir()).Programs.Single(p => p.Id == programId);

        var track = program.Tracks.Should().ContainSingle(t => t.Id == trackId).Subject;

        track.Days.Should().HaveCount(days);
        track.Days.SelectMany(d => d.Sessions).Count(s => s.Optional).Should().Be(optional);
    }

    [TestMethod]
    [DataRow("transform-20-burn", 3)]
    [DataRow("transform-20-balanced", 3)]
    [DataRow("transform-20-cut-shaun-a-thon", 9)]
    public void Transform20Workouts_TrackTheTransformersOfTheOfficialTracker(string workoutId, int transformers)
    {
        var workout = LoadCatalog(FindCatalogDir()).WorkoutsById[workoutId];

        workout.Metrics.Should().HaveCount(transformers).And.OnlyContain(m => m.Unit == MetricUnit.Reps);
    }

    [TestMethod]
    public void SessionStreamUrls_AreUniqueWithinATrackAndOnTheProgramsOwnPage()
    {
        foreach (var program in LoadCatalog(FindCatalogDir()).Programs)
        {
            foreach (var track in program.Tracks)
            {
                var urls = track.Days.SelectMany(d => d.Sessions).Select(s => s.StreamUrl).OfType<string>().ToList();

                urls.Should().OnlyHaveUniqueItems($"{program.Id}/{track.Id} links a session only when each day has its own video");
                urls.Should().OnlyContain(u => u.StartsWith(program.Links!.Official + "?slug="), program.Id);
            }
        }
    }

    [TestMethod]
    public void EveryHero_PassesHeroImagePolicy()
    {
        LoadCatalog(FindCatalogDir()).Programs.Should().OnlyContain(p => p.HeroImage != null && HeroImagePolicy.IsAllowed(p.HeroImage, null));
    }

    [TestMethod]
    public void EveryHero_IsAJpegOfAtMost150KB_AndBelongsToAProgram()
    {
        var catalogDir = FindCatalogDir();
        var ids = LoadCatalog(catalogDir).Programs.Select(p => p.Id).ToHashSet();
        var heroes = Directory.Exists(Path.Combine(catalogDir, "heroes")) ? Directory.GetFiles(Path.Combine(catalogDir, "heroes")) : [];

        heroes.Should().NotBeEmpty();
        foreach (var hero in heroes)
        {
            ids.Should().Contain(Path.GetFileNameWithoutExtension(hero), "a hero without a program is dead weight in every package");
            Path.GetExtension(hero).Should().Be(".jpg");
            new FileInfo(hero).Length.Should().BeLessThanOrEqualTo(150 * 1024, Path.GetFileName(hero));

            // JPEG files start with FF D8 FF.
            File.ReadAllBytes(hero).Take(3).Should().Equal((byte)0xFF, (byte)0xD8, (byte)0xFF);
        }
    }

    private static WorkoutCatalog LoadCatalog(string catalogDir) =>
        CatalogParser.Parse(
            1,
            File.ReadAllText(Path.Combine(catalogDir, "workouts.json")),
            Directory.GetFiles(Path.Combine(catalogDir, "programs"), "*.json").Select(File.ReadAllText));

    private static string FindCatalogDir()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "catalog");
            if (File.Exists(Path.Combine(candidate, "workouts.json")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("catalog/ not found above " + AppContext.BaseDirectory);
    }
}
