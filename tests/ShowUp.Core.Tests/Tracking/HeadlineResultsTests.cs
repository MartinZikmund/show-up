using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using ShowUp.Core.Catalog;
using ShowUp.Core.Tests.Storage;
using ShowUp.Core.Tests.ViewModels;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Tracking;

[TestClass]
public sealed class HeadlineResultsTests : StorageTestBase
{
    private const string One = "max-out";
    private const string Several = "fit-test";
    private const string Words = "diary";

    [TestMethod]
    public async Task Get_WorkoutWithOneMetric_ReturnsItsValue()
    {
        var (journal, id) = await CreateAsync(One, "rest", One);
        await SaveAsync(journal, id, 2, One, "time", new(465));

        (await journal.GetHeadlineResultsAsync(id)).Should().Equal(new HeadlineResult(2, 0, One, MetricUnit.Duration, new(465)));
    }

    [TestMethod]
    public async Task Get_WorkoutWithSeveralMetrics_IsLeftOut()
    {
        var (journal, id) = await CreateAsync(Several);
        await SaveAsync(journal, id, 0, Several, "jacks", new(40));

        (await journal.GetHeadlineResultsAsync(id)).Should().BeEmpty();
    }

    [TestMethod]
    public async Task Get_TextMetric_IsLeftOut()
    {
        var (journal, id) = await CreateAsync(Words);
        await SaveAsync(journal, id, 0, Words, "mood", new(null, "Great"));

        (await journal.GetHeadlineResultsAsync(id)).Should().BeEmpty();
    }

    [TestMethod]
    public async Task Get_NothingLogged_IsEmpty()
    {
        var (journal, id) = await CreateAsync(One);

        (await journal.GetHeadlineResultsAsync(id)).Should().BeEmpty();
        (await journal.GetHeadlineResultsAsync(Guid.NewGuid())).Should().BeEmpty();
    }

    [TestMethod]
    public void LastBefore_SameWorkoutTwice_ReturnsTheLaterEarlierDay()
    {
        HeadlineResult[] results = [Result(9, 500), Result(0, 300), Result(4, 400), Result(5, 999, "other")];

        HeadlineResults.LastBefore(results, One, 9).Should().Be(Result(4, 400));
    }

    [TestMethod]
    public void LastBefore_FirstTime_IsNull() =>
        HeadlineResults.LastBefore([Result(3, 300)], One, 3).Should().BeNull();

    private static HeadlineResult Result(int day, double value, string workoutId = One) =>
        new(day, 0, workoutId, MetricUnit.Duration, new(value));

    private static Task SaveAsync(JournalService journal, Guid id, int day, string workoutId, string metricId, MetricValue value) =>
        journal.SaveResultsAsync(MetricTarget.ForSession(id, day, 0, workoutId), new Dictionary<string, MetricValue> { [metricId] = value });

    private async Task<(JournalService Journal, Guid Id)> CreateAsync(params string[] days)
    {
        WeakReferenceMessenger messenger = new();
        var program = TestCatalog.Program("p", 1, days) with
        {
            Workouts =
            [
                new(One, "Max Out", 30, WorkoutKind.Cardio, null, [new("time", "Time", MetricUnit.Duration)]),
                new(Several, "Fit Test", 30, WorkoutKind.FitTest, null, [new("jacks", "Jacks", MetricUnit.Reps), new("jumps", "Jumps", MetricUnit.Reps)]),
                new(Words, "Diary", 5, WorkoutKind.Mixed, null, [new("mood", "Mood", MetricUnit.Text)]),
            ],
        };
        FakeCatalogService catalog = new(program);
        var enrollments = TestEnrollments.Create(new FakeTrackingRepository(Time), catalog, messenger);
        JournalService journal = new(enrollments, catalog, CreateNotesRepository(), CreateMetricsRepository(), messenger);
        return (journal, (await enrollments.EnrollAsync(program, program.Tracks[0], new(2026, 12, 1))).Id);
    }
}
