using System.Globalization;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Catalog;
using ShowUp.Core.Messages;
using ShowUp.Core.Storage;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.Tracking;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class ProgramResultsViewModelTests
{
    private static readonly DateOnly _start = new(2026, 11, 1);
    private static readonly Guid _enrollment = Guid.NewGuid();

    private static readonly Workout _fit = new("fit", "Fit Test", 30, WorkoutKind.FitTest, null, [new("row", "Row", MetricUnit.Weight)]);
    private static readonly Workout _sprint = new("sprint", "Sprint", 10, WorkoutKind.Cardio, null, [new("time", "Max Out Time", MetricUnit.Duration)]);

    private readonly StubJournalService _journal = new();
    private readonly RecordingJournalDialogs _dialogs = new();
    private readonly FakeAppPreferences _preferences = new() { UnitSystem = UnitSystem.Imperial };

    [TestMethod]
    public async Task Load_WorkoutsWithoutValues_CollapseToTheirNextDay()
    {
        _journal.Results = Build([Entry(0, "fit", "row", 10)]);
        var viewModel = Create(today: _start.AddDays(2));

        await viewModel.LoadAsync();

        viewModel.Tables.Select(t => t.Title).Should().Equal("Fit Test");
        viewModel.Pending.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Title = "Sprint", Detail = "ResultsPendingCrossFormat(2)", CanLog = false });
        viewModel.ShowEmptyState.Should().BeFalse();
    }

    [TestMethod]
    public async Task Pending_CrossedOff_LogsTheLatestCrossedDay()
    {
        _journal.Results = Build([]);
        _enrollments.Completions = [Crossed(0), Crossed(2), Crossed(1)];
        var viewModel = Create(today: _start.AddDays(3));
        await viewModel.LoadAsync();

        var fit = viewModel.Pending.Single(p => p.Title == "Fit Test");
        await fit.LogCommand!.ExecuteAsync(null);

        fit.Detail.Should().Be("ResultsPendingDoneFormat(3)");
        fit.LogName.Should().Be("ResultsPendingLogNameFormat(Fit Test)");
        _dialogs.Calls.Should().Equal("results:2:0");
    }

    [TestMethod]
    public async Task Pending_ReadOnlyProgram_OffersNoLogging()
    {
        _journal.Results = Build([]);
        _enrollments.Completions = [Crossed(0)];
        _enrollments.ReadOnlyIds.Add(_enrollment);
        var viewModel = Create(today: _start.AddDays(1));

        await viewModel.LoadAsync();

        viewModel.Pending.Select(p => (p.Detail, p.CanLog)).Should().Equal(("ResultsNotLoggedNextFormat(3)", false), ("ResultsNotLoggedNextFormat(2)", false));
    }

    [TestMethod]
    [DataRow(TrackingMode.Lenient, 2, "ResultsPendingCrossFormat(1)", "ResultsPendingCrossFormat(2)")]
    [DataRow(TrackingMode.Strict, 2, "ResultsPendingCrossFormat(3)", "ResultsPendingCrossFormat(4)")]
    [DataRow(TrackingMode.Strict, 10, "ResultsNotLogged", "ResultsNotLogged")]
    public async Task Pending_NothingCrossed_NamesTheFirstDayThatCanStillBeCrossed(TrackingMode mode, int dayOffset, string fit, string sprint)
    {
        _journal.Results = Build([]);
        _enrollments.Active!.Enrollment.Mode = mode;
        var viewModel = Create(today: _start.AddDays(dayOffset));

        await viewModel.LoadAsync();

        viewModel.Pending.Select(p => p.Detail).Should().Equal(fit, sprint);
        viewModel.Pending.Should().OnlyContain(p => !p.CanLog);
    }

    private static CompletedSession Crossed(int day) => new(day, 0, Guid.NewGuid(), _start.AddDays(day));

    [TestMethod]
    public async Task Load_TableColumns_StopAtTheNextOccurrence()
    {
        _journal.Results = Build([Entry(0, "fit", "row", 10)]);
        var viewModel = Create(today: _start);

        await viewModel.LoadAsync();

        viewModel.Tables.Single().Columns.Select(c => c.Label).Should().Equal("CalendarDayNumberFormat", "CalendarDayNumberFormat");
    }

    [TestMethod]
    [DataRow("cs-CZ", "1. lis")]
    [DataRow("en-US", "Nov 1")]
    [DataRow("en-GB", "1 Nov")]
    public async Task Load_ColumnDate_FollowsTheLanguage(string culture, string expected)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            _journal.Results = Build([Entry(0, "fit", "row", 10)]);
            var viewModel = Create(today: _start);

            await viewModel.LoadAsync();

            viewModel.Tables.Single().Columns[0].DateLabel.Should().Be(expected);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public async Task Load_Cell_SpeaksMetricColumnValueUnitAndChange()
    {
        _journal.Results = Build([Entry(0, "fit", "row", 10), Entry(2, "fit", "row", 12)]);
        var viewModel = Create(today: _start.AddDays(2));

        await viewModel.LoadAsync();

        var row = viewModel.Tables.Single().Rows.Single();
        row.UnitHint.Should().Be("MetricUnitLb");
        row.Cells[1].AutomationName.Should().Be("ResultsCellDeltaFormat(Row,CalendarDayNumberFormat,26.46 MetricUnitLb,+4.41)");
        row.Cells[1].IsBetter.Should().BeTrue();
    }

    [TestMethod]
    public void ViewLoaded_CalledTwice_ListensOnce()
    {
        var viewModel = Create(today: _start);

        viewModel.ViewLoaded();
        viewModel.ViewLoaded();
        var calls = _journal.ResultsCalls;
        _messenger.Send(new JournalChangedMessage());

        _journal.ResultsCalls.Should().Be(calls + 1);
        // The messenger holds it weakly: in Release the GC could take it before the message.
        GC.KeepAlive(viewModel);
    }

    [TestMethod]
    public async Task Load_Overlapping_RunsOneAtATime()
    {
        _journal.ResultsGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var viewModel = Create(today: _start);

        var first = viewModel.LoadAsync();
        var second = viewModel.LoadAsync();
        _journal.ResultsGate.SetResult();
        await Task.WhenAll(first, second);

        _journal.ResultsCalls.Should().Be(2);
        _journal.MaxConcurrentLoads.Should().Be(1);
    }

    private readonly WeakReferenceMessenger _messenger = new();
    private readonly RecordingEnrollmentService _enrollments = new() { Active = Enrollment(_enrollment, "p") };

    private static ActiveEnrollment Enrollment(Guid id, string programId)
    {
        var program = TestCatalog.Program(programId, 1, "fit");
        return new(new EnrollmentEntity { Id = id }, program, program.Tracks[0], new EnrollmentCalendar(_start, 1, []));
    }

    [TestMethod]
    public async Task Load_TwoPrograms_ShowsSwitcherAndSelectsOnPick()
    {
        var other = Enrollment(Guid.NewGuid(), "q");
        _enrollments.All.Add(other);
        var viewModel = Create(_start);
        await viewModel.LoadAsync();

        viewModel.ShowProgramSwitcher.Should().BeTrue();
        viewModel.SelectedProgram!.Id.Should().Be(_enrollment);
        await viewModel.SelectProgramAsync(viewModel.Programs[1]);

        _enrollments.SelectedEnrollmentId.Should().Be(other.Id);
        viewModel.ProgramName.Should().Be(other.Program.Name);
    }

    [TestMethod]
    public async Task NavigatedWithEnrollment_ShowsItWithoutSelecting()
    {
        var other = Enrollment(Guid.NewGuid(), "q");
        _enrollments.All.Add(other);
        var viewModel = Create(_start);

        viewModel.OnNavigatedTo(other.Id);
        await viewModel.LoadAsync();

        viewModel.ProgramName.Should().Be(other.Program.Name);
        viewModel.SelectedProgram!.Id.Should().Be(other.Id);
        _enrollments.SelectedEnrollmentId.Should().BeNull();
    }

    private ProgramResultsViewModel Create(DateOnly today)
    {
        FakeTimeProvider time = new(new DateTimeOffset(today.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        return new(
            _journal,
            _enrollments,
            _dialogs,
            new RecordingNavigationService(),
            _messenger,
            new FakeStringLocalizer(),
            _preferences,
            time,
            NullLogger<ProgramResultsViewModel>.Instance);
    }

    // Days: 0 fit, 1 sprint, 2 fit, 3 sprint, 4 fit.
    private static IReadOnlyList<ResultsTable> Build(IEnumerable<MetricEntryEntity> entries) =>
        ResultsTable.Build(
            [Day("fit"), Day("sprint"), Day("fit"), Day("sprint"), Day("fit")],
            i => _start.AddDays(i),
            new Dictionary<string, Workout> { ["fit"] = _fit, ["sprint"] = _sprint },
            entries,
            [],
            []);

    private static ScheduleDay Day(string workoutId) => new([new ScheduledSession(workoutId)]);

    private static MetricEntryEntity Entry(int day, string workout, string metric, double value) => new()
    {
        EnrollmentId = _enrollment,
        DayIndex = day,
        SessionIndex = 0,
        SubjectKey = SubjectKeys.Session(_enrollment, day, 0),
        WorkoutId = workout,
        MetricId = metric,
        Value = value,
    };
}
