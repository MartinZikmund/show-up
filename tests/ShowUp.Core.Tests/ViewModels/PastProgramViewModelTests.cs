using System.Globalization;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Storage;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.Tracking;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class PastProgramViewModelTests
{
    private static readonly DateOnly _today = new(2026, 11, 21);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeTrackingRepository _repository;
    private readonly FakeCatalogService _catalog = new(TestCatalog.Program("p", 1, "run", "run", "abs", "fit", "run", "rest", "rest", "run", "run"));
    private readonly RecordingNavigationService _navigation = new();
    private readonly RecordingJournalDialogs _journalDialogs = new();
    private readonly PastProgramViewModel _viewModel;

    public PastProgramViewModelTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("en-US");
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _repository = new(_time);
        WeakReferenceMessenger messenger = new();
        _viewModel = new(
            TestEnrollments.Create(_repository, _catalog, messenger),
            _catalog,
            new StubJournalService(),
            _journalDialogs,
            _navigation,
            messenger,
            new FakeStringLocalizer(),
            new FakeAppPreferences(),
            _time,
            NullLogger<PastProgramViewModel>.Instance);
    }

    // Days 1 and 3 crossed, stopped on day 4, looked at a week later.
    private async Task<Guid> StoppedAsync()
    {
        var row = await _repository.EnrollAsync("p", 1, "t", _today.AddDays(-3));
        await _repository.CrossSessionAsync(row.Id, 0, 0, row.StartDate);
        await _repository.CrossSessionAsync(row.Id, 2, 0, row.StartDate.AddDays(2));
        await _repository.EndEnrollmentAsync(row.Id, EnrollmentEndReason.Abandoned);
        _time.Advance(TimeSpan.FromDays(7));
        return row.Id;
    }

    [TestMethod]
    public async Task Load_StoppedProgram_ShowsItsWeeksAsTheyWereAtTheEnd()
    {
        _viewModel.OnNavigatedTo(await StoppedAsync());

        await _viewModel.LoadAsync();

        _viewModel.PageTitle.Should().Be("Program p r1");
        _viewModel.StatusText.Should().Be("HistoryStatusStopped");
        _viewModel.Weeks.Select(w => w.Days.Count).Should().Equal(7, 2);
        var days = _viewModel.Weeks.SelectMany(w => w.Days).ToList();
        days.Where(d => d.IsComplete).Select(d => d.DayNumber).Should().Equal(1, 3);
        days.Where(d => d.IsMissed).Select(d => d.DayNumber).Should().Equal([2], "days from the end on were never missed");
        days.Should().OnlyContain(d => !d.IsToday && d.IsEnded);
        days[^1].AutomationName.Should().NotContain("CalendarDayUpcoming").And.NotContain("CalendarDayLocked");
    }

    [TestMethod]
    public async Task Load_StruckOutSeenFurtherWest_ShowsAllThreeStrikes()
    {
        // Struck out at 12:05 in Prague, when it's 6:05 in New York and the last missed day is still open there.
        _time.AdjustTime(new DateTimeOffset(_today.ToDateTime(new TimeOnly(11, 5)), TimeSpan.Zero));
        var failed = await _repository.EnrollAsync("p", 1, "t", _today.AddDays(-3));
        failed.Mode = TrackingMode.Strict;
        failed.StrikesSince = _today.AddDays(-3);
        await _repository.FailEnrollmentAsync(failed.Id, [0, 1, 2]);
        _time.Advance(TimeSpan.FromDays(2));
        _time.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("America/New_York"));
        _viewModel.OnNavigatedTo(failed.Id);

        await _viewModel.LoadAsync();

        var days = _viewModel.Weeks.SelectMany(w => w.Days).ToList();
        days.Select(d => d.StrikeNumber).Should().Equal(1, 2, 3, 0, 0, 0, 0, 0, 0);
        days[2].IsMissed.Should().BeTrue();
    }

    [TestMethod]
    public async Task OpenDay_ShowsTheDaysDetails()
    {
        _viewModel.OnNavigatedTo(await StoppedAsync());
        await _viewModel.LoadAsync();

        await _viewModel.OpenDayCommand.ExecuteAsync(_viewModel.Weeks[0].Days[2]);

        _journalDialogs.Calls.Should().Equal("day:2");
    }

    [TestMethod]
    public async Task Load_ProgramRemovedMeanwhile_GoesBack()
    {
        var id = await StoppedAsync();
        _viewModel.OnNavigatedTo(id);
        await _viewModel.LoadAsync();
        await _repository.RemoveEndedEnrollmentAsync(id);

        await _viewModel.LoadAsync();

        _navigation.BackCount.Should().Be(1);
    }
}
