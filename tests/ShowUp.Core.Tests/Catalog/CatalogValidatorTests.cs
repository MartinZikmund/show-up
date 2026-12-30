using AwesomeAssertions;
using ShowUp.Core.Catalog;

namespace ShowUp.Core.Tests.Catalog;

[TestClass]
public class CatalogValidatorTests
{
    [TestMethod]
    public void Validate_SampleCatalog_ReturnsNoErrors() => Validate(c => c).Should().BeEmpty();

    [TestMethod]
    public void Validate_UnknownWorkoutReference_ReturnsError()
    {
        var errors = Validate(c => WithProgram(c, p => p with
        {
            Tracks = [p.Tracks[0] with { Phases = [new ProgramPhase("P", [new ScheduleWeek(Week(new ScheduledSession("nope")))])] }],
        }));

        errors.Should().ContainSingle(e => e.Contains("nope"));
    }

    [TestMethod]
    public void Validate_UnknownAlternateReference_ReturnsError()
    {
        var errors = Validate(c => WithProgram(c, p => p with
        {
            Tracks = [p.Tracks[0] with { Phases = [new ProgramPhase("P", [new ScheduleWeek(Week(new ScheduledSession("cardio", ["ghost"])))])] }],
        }));

        errors.Should().ContainSingle(e => e.Contains("ghost"));
    }

    [TestMethod]
    public void Validate_CommunityWithOneSource_ReturnsError()
    {
        var errors = Validate(c => WithProgram(c, p => p with { Verification = VerificationLevel.Community }));

        errors.Should().ContainSingle(e => e.Contains("source"));
    }

    [TestMethod]
    public void Validate_OfficialWithoutSource_ReturnsError()
    {
        var errors = Validate(c => WithProgram(c, p => p with { Sources = [] }));

        errors.Should().ContainSingle(e => e.Contains("source"));
    }

    [TestMethod]
    public void Validate_WeekWithEightDays_ReturnsError()
    {
        var day = new ScheduleDay([new ScheduledSession("rest")]);
        var errors = Validate(c => WithProgram(c, p => p with
        {
            Tracks = [p.Tracks[0] with { Phases = [new ProgramPhase("P", [new ScheduleWeek([.. Enumerable.Repeat(day, 8)])])] }],
        }));

        errors.Should().ContainSingle(e => e.Contains("8 days"));
    }

    [TestMethod]
    public void Validate_DuplicateProgramIds_ReturnsError()
    {
        var errors = Validate(c => c with { Programs = [c.Programs[0], c.Programs[0]] });

        errors.Should().ContainSingle(e => e.Contains("Duplicate program id"));
    }

    [TestMethod]
    public void Validate_TwoRevisionsOfSameProgram_IsValid()
    {
        var errors = Validate(c => c with { Programs = [c.Programs[0], c.Programs[0] with { Revision = c.Programs[0].Revision + 1 }] });

        errors.Should().BeEmpty();
    }

    [TestMethod]
    public void Validate_DuplicateIdAndRevision_ReturnsError()
    {
        var errors = Validate(c => c with { Programs = [c.Programs[0], c.Programs[0] with { Name = "Other" }] });

        errors.Should().ContainSingle(e => e.Contains("Duplicate program id"));
    }

    [TestMethod]
    public void Validate_NullFieldsOnConstructedObjects_DoesNotThrow()
    {
        WorkoutProgram broken = new("p", 1, "P", "F", "D", null, null!, VerificationLevel.Official, null!, new DateOnly(2026, 1, 1), null!);

        Func<IReadOnlyList<string>> act = () => CatalogValidator.Validate(new WorkoutCatalog(1, [], [broken]));

        act.Should().NotThrow();
    }

    [TestMethod]
    public void Validate_DuplicateWorkoutIds_ReturnsError()
    {
        var errors = Validate(c => c with { Workouts = [.. c.Workouts, c.Workouts[0]] });

        errors.Should().Contain(e => e.Contains("Duplicate workout id"));
    }

    [TestMethod]
    [DataRow("red")]
    [DataRow("#FFF")]
    [DataRow("#GGGGGG")]
    public void Validate_BadAccentColor_ReturnsError(string color)
    {
        var errors = Validate(c => WithProgram(c, p => p with { AccentColor = color }));

        errors.Should().ContainSingle(e => e.Contains("accent"));
    }

    [TestMethod]
    public void IsRestDay_AllSessionsRest_ReturnsTrue()
    {
        var catalog = Sample();

        new ScheduleDay([new ScheduledSession("rest")]).IsRestDay(catalog.WorkoutsById).Should().BeTrue();
        new ScheduleDay([new ScheduledSession("rest"), new ScheduledSession("abs")]).IsRestDay(catalog.WorkoutsById).Should().BeFalse();
    }

    [TestMethod]
    public void Validator_DuplicateMetricId_ReturnsError()
    {
        var errors = Validate(c => c with
        {
            Workouts =
            [
                .. c.Workouts.Skip(1),
                c.Workouts[0] with { Metrics = [new("reps", "Reps", MetricUnit.Reps), new("reps", "Again", MetricUnit.Count)] },
            ],
        });

        errors.Should().ContainSingle(e => e.Contains("duplicate metric id 'reps'"));
    }

    [TestMethod]
    public void Validate_UniqueMetricIds_ReturnsNoErrors()
    {
        var errors = Validate(c => c with
        {
            Workouts = [.. c.Workouts.Skip(1), c.Workouts[0] with { Metrics = [new("a", "A", MetricUnit.Reps), new("b", "B", MetricUnit.Duration)] }],
        });

        errors.Should().BeEmpty();
    }

    [TestMethod]
    public void Validate_CustomProgramWithOwnWorkouts_ReturnsNoErrors()
    {
        var errors = Validate(c => WithProgram(c, CustomWithOwnWorkout));

        errors.Should().BeEmpty();
    }

    [TestMethod]
    public void Validate_CatalogProgramWithWorkouts_ReturnsError()
    {
        var errors = Validate(c => WithProgram(c, p => CustomWithOwnWorkout(p) with { Verification = VerificationLevel.Official, Sources = p.Sources }));

        errors.Should().ContainSingle(e => e.Contains("only custom programs carry workouts"));
    }

    [TestMethod]
    public void Validate_CustomWorkoutWithoutTheProgramPrefix_ReturnsError()
    {
        var errors = Validate(c => WithProgram(c, p => CustomWithOwnWorkout(p) is var custom
            ? custom with { Workouts = [custom.Workouts![0] with { Id = "jog" }], Tracks = [Track(new ScheduledSession("jog"))] }
            : p));

        errors.Should().ContainSingle(e => e.Contains("workout 'jog' must start with 'custom-1-'"));
    }

    [TestMethod]
    public void Validate_CustomWorkoutDuplicatingAnId_ReturnsError()
    {
        var errors = Validate(c => WithProgram(c, p => CustomWithOwnWorkout(p) is var custom
            ? custom with { Workouts = [custom.Workouts![0], custom.Workouts[0]] }
            : p));

        errors.Should().ContainSingle(e => e.Contains("duplicate workout id 'custom-1-1'"));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("  ")]
    public void Validate_CatalogProgramWithoutPublisher_ReturnsError(string? publisher)
    {
        var errors = Validate(c => WithProgram(c, p => p with { Publisher = publisher }));

        errors.Should().ContainSingle(e => e.Contains("publisher"));
    }

    [TestMethod]
    public void Validate_CustomProgramWithoutPublisher_IsValid()
    {
        var errors = Validate(c => WithProgram(c, p => CustomWithOwnWorkout(p) with { Publisher = null, Links = null }));

        errors.Should().BeEmpty();
    }

    [TestMethod]
    public void Validate_NoLinks_IsValid() => Validate(c => WithProgram(c, p => p with { Links = null })).Should().BeEmpty();

    [TestMethod]
    [DataRow("http://example.com/program")]
    [DataRow("ftp://example.com/program")]
    [DataRow("javascript:alert(1)")]
    [DataRow("example.com/program")]
    [DataRow("/relative")]
    [DataRow("")]
    public void Validate_LinkThatIsNotHttps_ReturnsError(string url)
    {
        var errors = Validate(c => WithProgram(c, p => p with { Links = new ProgramLinks(Official: url) }));

        errors.Should().ContainSingle(e => e.Contains("official") && e.Contains("https"));
    }

    [TestMethod]
    [DataRow("https://example.com/p?ref=abc")]
    [DataRow("https://example.com/p?x=1&REF=abc")]
    [DataRow("https://example.com/p?aff=1")]
    [DataRow("https://example.com/p?affiliate_id=7")]
    [DataRow("https://example.com/p?utm_source=app")]
    [DataRow("https://example.com/p?utm_campaign=a")]
    [DataRow("https://example.com/p?tag=showup-20")]
    public void Validate_LinkWithTrackingParameter_ReturnsError(string url)
    {
        var errors = Validate(c => WithProgram(c, p => p with { Links = new ProgramLinks(Buy: url) }));

        errors.Should().ContainSingle(e => e.Contains("buy") && e.Contains("tracking"));
    }

    [TestMethod]
    [DataRow("https://example.com/p")]
    [DataRow("https://www.youtube.com/playlist?list=PLabc123")]
    [DataRow("https://example.com/p?reference=1&tags=2&format=pdf")]
    public void Validate_CleanHttpsLinks_AreValid(string url)
    {
        var errors = Validate(c => WithProgram(c, p => p with { Links = new ProgramLinks(url, url, url) }));

        errors.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("http://watch.example/w", "https")]
    [DataRow("watch.example/w", "https")]
    [DataRow("https://watch.example/w?utm_source=app", "tracking")]
    [DataRow("https://watch.example/w?tag=x", "tracking")]
    public void Validate_BadWorkoutStreamUrl_ReturnsError(string url, string reason)
    {
        var errors = Validate(c => c with { Workouts = [c.Workouts[0] with { StreamUrl = url }, .. c.Workouts.Skip(1)] });

        errors.Should().ContainSingle(e => e.Contains("streamUrl") && e.Contains(reason));
    }

    [TestMethod]
    public void Validate_CleanWorkoutStreamUrl_IsValid() =>
        Validate(c => c with { Workouts = [c.Workouts[0] with { StreamUrl = "https://www.youtube.com/watch?v=abc_DEF-123" }, .. c.Workouts.Skip(1)] }).Should().BeEmpty();

    [TestMethod]
    [DataRow("http://watch.example/w", "https")]
    [DataRow("https://watch.example/w?utm_source=app", "tracking")]
    public void Validate_BadSessionStreamUrl_ReturnsError(string url, string reason)
    {
        var errors = Validate(c => WithProgram(c, p => p with { Tracks = [Track(new ScheduledSession("rest", StreamUrl: url))] }));

        errors.Should().ContainSingle(e => e.Contains("day 1") && e.Contains("streamUrl") && e.Contains(reason));
    }

    [TestMethod]
    public void Validate_CleanSessionStreamUrl_IsValid() =>
        Validate(c => WithProgram(c, p => p with { Tracks = [Track(new ScheduledSession("rest", StreamUrl: "https://watch.example/w?slug=day-1"))] })).Should().BeEmpty();

    [TestMethod]
    public void Validate_CustomProgramWithLinks_ReturnsError()
    {
        var errors = Validate(c => WithProgram(c, p => CustomWithOwnWorkout(p) with { Links = new ProgramLinks(Official: "https://example.com") }));

        errors.Should().ContainSingle(e => e.Contains("custom") && e.Contains("links"));
    }

    private static WorkoutProgram CustomWithOwnWorkout(WorkoutProgram p) => p with
    {
        Id = "custom-1",
        Verification = VerificationLevel.Custom,
        Sources = [],
        Publisher = null,
        Links = null,
        Workouts = [new Workout("custom-1-1", "Jog", 20, WorkoutKind.Cardio, null)],
        Tracks = [Track(new ScheduledSession("custom-1-1"))],
    };

    private static ProgramTrack Track(ScheduledSession first) => new("main", "Main", [new ProgramPhase("P", [new ScheduleWeek(Week(first))])]);

    private static IReadOnlyList<ScheduleDay> Week(ScheduledSession first) =>
        [new ScheduleDay([first]), .. Enumerable.Repeat(new ScheduleDay([new ScheduledSession("rest")]), 6)];

    private static WorkoutCatalog WithProgram(WorkoutCatalog c, Func<WorkoutProgram, WorkoutProgram> edit) =>
        c with { Programs = [edit(c.Programs[0])] };

    private static IReadOnlyList<string> Validate(Func<WorkoutCatalog, WorkoutCatalog> edit) =>
        CatalogValidator.Validate(edit(Sample()));

    private static WorkoutCatalog Sample() => CatalogParser.Parse(
        1,
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Catalog", "Fixtures", "sample-workouts.json")),
        [File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Catalog", "Fixtures", "sample-program.json"))]);
}
