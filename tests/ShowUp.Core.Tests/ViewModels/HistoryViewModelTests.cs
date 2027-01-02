using System.Globalization;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Catalog;
using ShowUp.Core.Messages;
using ShowUp.Core.Navigation;
using ShowUp.Core.Storage;
using ShowUp.Core.Tests.Entitlements;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.Tracking;
using ShowUp.Core.ViewModels;
using ShowUp.Services.Dialogs;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class HistoryViewModelTests
{
    private static readonly DateOnly _today = new(2026, 11, 21);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeTrackingRepository _repository;
    private readonly FakeEntitlementService _entitlements = new() { IsPro = true };
    private readonly FakeCatalogService _catalog = new(
        TestCatalog.Program("old", 1, "run", "run", "abs", "fit", "run", "rest", "rest"),
        TestCatalog.Program("new", 1, "run", "run", "abs", "run", "run", "rest", "rest"));
    private readonly FakeSyncedSettings _settings = new();
    private readonly WeakReferenceMessenger _messenger = new();
    private readonly RecordingNavigationService _navigation = new();
    private readonly RecordingSectionNavigator _navigator = new();
    private readonly StubFinishedProgramDialog _finishedDialog = new();
    private readonly RecordingDialogService _dialogs = new();
    private readonly StubConfirmationDialogService _confirmation = new();
    private ActiveEnrollmentService _service = null!;

    public HistoryViewModelTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("en-US");
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _repository = new(_time);
    }

    [TestMethod]
    public async Task Free_ShowsOnlyCurrentProgram()
    {
        _entitlements.IsPro = false;
        var first = await _repository.EnrollAsync("old", 1, "t", _today.AddDays(-20));
        await _repository.ReplaceEnrollmentAsync(first.Id, EnrollmentEndReason.Abandoned, "new", 1, "t", _today.AddDays(-3));
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Select(p => p.Name).Should().Equal("Program new r1");
        viewModel.ShowGate.Should().BeTrue();
    }

    [TestMethod]
    public async Task Program_WithABreak_SaysHowManyDays()
    {
        await _repository.EnrollAsync("new", 1, "t", _today.AddDays(-3));
        var viewModel = Create();
        await _service.TakeBreakAsync(_today.AddDays(-2), null);

        await viewModel.LoadAsync();

        viewModel.Programs.Single().DatesText.Should().EndWith(" · BreakDays_Other(3)");
        viewModel.Programs.Single().StatusText.Should().Be("HistoryStatusPaused");
    }

    [TestMethod]
    public async Task OpenPast_EndedProgram_OpensItsCalendar()
    {
        var viewModel = await LoadWithEndedProgramAsync();

        viewModel.OpenPastCommand.Execute(viewModel.Programs[1]);
        viewModel.OpenPastCommand.Execute(viewModel.Programs[0]);

        _navigation.Navigations.Should().Equal((typeof(PastProgramViewModel), viewModel.Programs[1].EnrollmentId));
    }

    [TestMethod]
    public async Task Remove_Confirmed_NamesTheWorkoutsAndRemovesTheProgram()
    {
        var viewModel = await LoadWithEndedProgramAsync();

        await viewModel.RemoveCommand.ExecuteAsync(viewModel.Programs[1]);

        _confirmation.Destructive.Should().Equal(("HistoryRemoveTitleFormat(Program old r1)", "Remove", "HistoryRemoveKeep"));
        _confirmation.Asked[0].Text.Should().Be("HistoryRemoveText_Other(2)");
        viewModel.Programs.Select(p => p.Name).Should().Equal("Program new r1");
    }

    [TestMethod]
    public async Task Remove_Declined_KeepsTheProgram()
    {
        var viewModel = await LoadWithEndedProgramAsync();
        _confirmation.Result = ConfirmationResult.Denied;

        await viewModel.RemoveCommand.ExecuteAsync(viewModel.Programs[1]);

        viewModel.Programs.Should().HaveCount(2);
    }

    [TestMethod]
    public async Task Remove_ARunningProgram_DoesNotAsk()
    {
        var viewModel = await LoadWithEndedProgramAsync();

        await viewModel.RemoveCommand.ExecuteAsync(viewModel.Programs[0]);

        _confirmation.Asked.Should().BeEmpty();
        viewModel.Programs.Should().HaveCount(2);
    }

    // "new" runs, "old" was stopped with two workouts crossed.
    private async Task<HistoryViewModel> LoadWithEndedProgramAsync()
    {
        var old = await _repository.EnrollAsync("old", 1, "t", _today.AddDays(-20));
        await _repository.CrossSessionAsync(old.Id, 0, 0, old.StartDate);
        await _repository.CrossSessionAsync(old.Id, 1, 0, old.StartDate.AddDays(1));
        await _repository.ReplaceEnrollmentAsync(old.Id, EnrollmentEndReason.Abandoned, "new", 1, "t", _today);
        var viewModel = Create();
        await viewModel.LoadAsync();
        return viewModel;
    }

    [TestMethod]
    public async Task Free_ShowsOnlyThirtyDaysOfBonuses_AndGatesTheRest()
    {
        _entitlements.IsPro = false;
        await _repository.LogBonusAsync(null, "Recent", _today.AddDays(-29), 20);
        await _repository.LogBonusAsync(null, "Old", _today.AddDays(-30), null);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.BonusMonths.SelectMany(m => m.Items).Select(b => b.Title).Should().Equal("Recent");
        viewModel.ShowGate.Should().BeTrue();
    }

    [TestMethod]
    public async Task Free_WithNothingHidden_ShowsNoGate()
    {
        _entitlements.IsPro = false;
        await _repository.EnrollAsync("new", 1, "t", _today);
        await _repository.LogBonusAsync(null, "Recent", _today, 20);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.ShowGate.Should().BeFalse();
    }

    [TestMethod]
    public async Task Pro_ShowsEndedPrograms()
    {
        var first = await _repository.EnrollAsync("old", 1, "t", _today.AddDays(-20));
        var second = await _repository.ReplaceEnrollmentAsync(first.Id, EnrollmentEndReason.Abandoned, "new", 1, "t", _today.AddDays(-3));
        _time.Advance(TimeSpan.FromHours(1));
        await _repository.ReplaceEnrollmentAsync(second.Id, EnrollmentEndReason.Finished, "old", 1, "t", _today);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Select(p => (p.Name, p.Status)).Should().Equal(
            ("Program old r1", HistoryStatus.Active),
            ("Program new r1", HistoryStatus.Finished),
            ("Program old r1", HistoryStatus.Stopped));
        viewModel.ShowGate.Should().BeFalse();
    }

    [TestMethod]
    public async Task Program_ShowsDaysCrossedAndLongestStreak()
    {
        var enrollment = await _repository.EnrollAsync("new", 1, "t", _today.AddDays(-4));
        foreach (var day in new[] { 0, 1, 2, 4 })
        {
            await _repository.CrossSessionAsync(enrollment.Id, day, 0, _today.AddDays(day - 4));
        }

        var viewModel = Create();

        await viewModel.LoadAsync();

        var program = viewModel.Programs.Should().ContainSingle().Subject;
        program.ProgressText.Should().Be("TodayDayFormat(5,7)");
        program.CrossedText.Should().Be("HistoryCrossedFormat(4)");
        program.BestText.Should().Be("CalendarLongestStreakFormat(4)", "lenient forgives the one missed day that week");
        program.DatesText.Should().Be("HistoryStartedFormat(11/17/2026)");
    }

    [TestMethod]
    public async Task EndedProgram_ShowsDateRange_AndNoLinks()
    {
        var first = await _repository.EnrollAsync("old", 1, "t", _today.AddDays(-20));
        await _repository.ReplaceEnrollmentAsync(first.Id, EnrollmentEndReason.Abandoned, "new", 1, "t", _today);
        var viewModel = Create();

        await viewModel.LoadAsync();

        var ended = viewModel.Programs.Single(p => !p.IsActive);
        ended.DatesText.Should().Be("HistoryRangeFormat(11/1/2026,11/21/2026)");
        ended.ShowResultsLink.Should().BeFalse();
        await viewModel.OpenCalendarCommand.ExecuteAsync(ended);
        _navigator.Sections.Should().BeEmpty();
    }

    [TestMethod]
    public async Task ActiveProgramWithMetrics_OpensResultsForThatEnrollment()
    {
        var enrollment = await _repository.EnrollAsync("old", 1, "t", _today);
        var viewModel = Create();
        await viewModel.LoadAsync();

        var program = viewModel.Programs.Single();
        viewModel.OpenResultsCommand.Execute(program);

        program.ShowResultsLink.Should().BeTrue();
        _navigation.Navigations.Should().Equal((typeof(ProgramResultsViewModel), (object?)enrollment.Id));
    }

    [TestMethod]
    public async Task ProgramWithoutMetrics_HasNoResultsLink()
    {
        await _repository.EnrollAsync("new", 1, "t", _today);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Single().ShowResultsLink.Should().BeFalse();
    }

    [TestMethod]
    public async Task ActiveProgram_OpensCalendar()
    {
        var enrollment = await _repository.EnrollAsync("new", 1, "t", _today);
        var viewModel = Create();
        await viewModel.LoadAsync();

        await viewModel.OpenCalendarCommand.ExecuteAsync(viewModel.Programs.Single());

        _service.SelectedEnrollmentId.Should().Be(enrollment.Id);
        _navigator.Sections.Should().Equal(NavigationSection.Calendar);
    }

    [TestMethod]
    public async Task Bonus_GroupsByMonth()
    {
        await _repository.LogBonusAsync(null, "Oct run", new DateOnly(2026, 10, 30), 30);
        await _repository.LogBonusAsync(null, "Early Nov", new DateOnly(2026, 11, 2), null);
        await _repository.LogBonusAsync(null, "Late Nov", new DateOnly(2026, 11, 20), 45);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.BonusMonths.Select(m => m.Header).Should().Equal("November 2026", "October 2026");
        viewModel.BonusMonths[0].Items.Select(b => b.Title).Should().Equal("Late Nov", "Early Nov");
        viewModel.BonusMonths[0].Items[0].DurationText.Should().Be("TodayDurationFormat(45)");
        viewModel.BonusMonths[0].Items[1].DurationText.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Load_NothingYet_ShowsEmptyState()
    {
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.ShowEmptyState.Should().BeTrue();
    }

    [TestMethod]
    public async Task TrackingChanged_Reloads()
    {
        var viewModel = Create();
        viewModel.ViewLoaded();
        await viewModel.LoadAsync();
        await _repository.LogBonusAsync(null, "Late", _today, 10);
        TaskCompletionSource reloaded = new();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(HistoryViewModel.HasBonuses))
            {
                reloaded.TrySetResult();
            }
        };

        _messenger.Send(new TrackingChangedMessage());

        await reloaded.Task.WaitAsync(TimeSpan.FromSeconds(5));
        viewModel.HasBonuses.Should().BeTrue();
        viewModel.ViewUnloaded();
    }

    [TestMethod]
    public async Task DataChanged_Reloads()
    {
        var viewModel = Create();
        viewModel.ViewLoaded();
        await viewModel.LoadAsync();
        await _repository.LogBonusAsync(null, "Synced in", _today, 10);
        TaskCompletionSource reloaded = new();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(HistoryViewModel.HasBonuses))
            {
                reloaded.TrySetResult();
            }
        };

        _messenger.Send(new DataChangedMessage());

        await reloaded.Task.WaitAsync(TimeSpan.FromSeconds(5));
        viewModel.HasBonuses.Should().BeTrue();
        viewModel.ViewUnloaded();
    }

    [TestMethod]
    public async Task Dates_FollowTheCulture()
    {
        await _repository.EnrollAsync("new", 1, "t", _today.AddDays(-4));
        await _repository.LogBonusAsync(null, "Run", _today, null);
        CultureInfo.CurrentCulture = new CultureInfo("cs-CZ");
        var czech = Create();
        await czech.LoadAsync();
        CultureInfo.CurrentCulture = new CultureInfo("en-US");
        var english = Create();
        await english.LoadAsync();

        czech.Programs.Single().DatesText.Should().Be("HistoryStartedFormat(17.11.2026)");
        english.Programs.Single().DatesText.Should().Be("HistoryStartedFormat(11/17/2026)");
        czech.BonusMonths.Single().Header.Should().Be("Listopad 2026");
        english.BonusMonths.Single().Header.Should().Be("November 2026");
        czech.BonusMonths.Single().Items.Single().DateText.Should().Be("so 21. listopadu");
        english.BonusMonths.Single().Items.Single().DateText.Should().Be("Sat November 21");
    }

    [TestMethod]
    public async Task EndedProgram_CountsCrossedDaysAndBestStreakUpToItsEnd()
    {
        var first = await _repository.EnrollAsync("new", 1, "t", _today.AddDays(-10));
        foreach (var day in new[] { 0, 1, 2, 4, 5 })
        {
            await _repository.CrossSessionAsync(first.Id, day, 0, _today.AddDays(day - 10));
        }

        first.Mode = TrackingMode.Strict;

        await _repository.ReplaceEnrollmentAsync(first.Id, EnrollmentEndReason.Abandoned, "old", 1, "t", _today);
        var viewModel = Create();

        await viewModel.LoadAsync();

        var ended = viewModel.Programs.Single(p => p.Status == HistoryStatus.Stopped);
        ended.CrossedText.Should().Be("HistoryCrossedFormat(5)");
        ended.BestText.Should().Be("CalendarLongestStreakFormat(3)");
        ended.ProgressText.Should().Be("ProgramDays_Other(7)");
    }

    [TestMethod]
    public async Task StruckOut_ShowsHonestlyWithTheDayItEnded()
    {
        var failed = await _repository.EnrollAsync("old", 1, "t", _today.AddDays(-5));
        failed.Mode = TrackingMode.Strict;
        failed.StrikesSince = _today.AddDays(-5);
        await _repository.BackfillAsync(failed.Id, [new(0, 0, _today.AddDays(-5))]);
        await _repository.FailEnrollmentAsync(failed.Id, [0, 1, 2]);
        var viewModel = Create();

        await viewModel.LoadAsync();

        var program = viewModel.Programs.Should().ContainSingle().Subject;
        program.Status.Should().Be(HistoryStatus.StruckOut);
        program.StatusText.Should().Be("HistoryStatusStruckOut");
        program.ProgressText.Should().Be("HistoryStruckOutDayFormat(4,7)", "days 1-3 missed, the third strike was day 4");
    }

    [TestMethod]
    public async Task StruckOut_OnADeviceFurtherWest_StillSaysTheDayItEnded()
    {
        // Struck out at 12:05 in Prague, when it's 6:05 in New York and the last missed day is still open there.
        _time.AdjustTime(new DateTimeOffset(_today.AddDays(-1).ToDateTime(new TimeOnly(11, 5)), TimeSpan.Zero));
        var failed = await _repository.EnrollAsync("old", 1, "t", _today.AddDays(-5));
        failed.Mode = TrackingMode.Strict;
        failed.StrikesSince = _today.AddDays(-5);
        await _repository.BackfillAsync(failed.Id, [new(0, 0, _today.AddDays(-5))]);
        await _repository.FailEnrollmentAsync(failed.Id, [1, 2, 3]);
        _time.Advance(TimeSpan.FromDays(2));
        _time.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("America/New_York"));
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Single().ProgressText.Should().Be("HistoryStruckOutDayFormat(4,7)");
    }

    [TestMethod]
    public async Task Free_WithSeveralActive_ShowsTheNewestUntilAPrimaryIsChosen()
    {
        _entitlements.IsPro = false;
        await _repository.EnrollAsync("old", 1, "t", _today.AddDays(-5));
        _time.Advance(TimeSpan.FromMinutes(1));
        await _repository.EnrollAsync("new", 1, "t", _today.AddDays(-2));
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Select(p => p.Name).Should().Equal("Program new r1");
        viewModel.ShowGate.Should().BeTrue();
    }

    [TestMethod]
    public async Task Free_WithSeveralActive_ShowsTheChosenPrimary()
    {
        _entitlements.IsPro = false;
        var older = await _repository.EnrollAsync("old", 1, "t", _today.AddDays(-5));
        _time.Advance(TimeSpan.FromMinutes(1));
        await _repository.EnrollAsync("new", 1, "t", _today.AddDays(-2));
        _settings.Values[ActiveEnrollmentService.PrimaryKey] = older.Id.ToString("D");
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Select(p => p.Name).Should().Equal("Program old r1");
    }

    [TestMethod]
    public async Task Free_WithOnlyEndedPrograms_ShowsTheMostRecentOne()
    {
        _entitlements.IsPro = false;
        var first = await _repository.EnrollAsync("old", 1, "t", _today.AddDays(-20));
        var second = await _repository.ReplaceEnrollmentAsync(first.Id, EnrollmentEndReason.Finished, "new", 1, "t", _today.AddDays(-10));
        _time.Advance(TimeSpan.FromHours(1));
        await _repository.EndEnrollmentAsync(second.Id, EnrollmentEndReason.Abandoned);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Select(p => (p.Name, p.Status)).Should().Equal(("Program new r1", HistoryStatus.Stopped));
        viewModel.ShowGate.Should().BeTrue();
    }

    [TestMethod]
    public async Task PinnedRevisionGone_FallsBackToTheLatestRevision()
    {
        await _repository.EnrollAsync("new", 9, "t", _today);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Select(p => p.Name).Should().Equal("Program new r1");
    }

    [TestMethod]
    public async Task ProgramGoneFromTheCatalog_IsSkipped()
    {
        await _repository.EnrollAsync("vanished", 1, "t", _today);
        await _repository.EnrollAsync("new", 1, "t", _today);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Select(p => p.Name).Should().Equal("Program new r1");
    }

    [TestMethod]
    public async Task Program_LinksNameTheirProgram()
    {
        await _repository.EnrollAsync("old", 1, "t", _today);
        var viewModel = Create();

        await viewModel.LoadAsync();

        var program = viewModel.Programs.Single();
        program.CalendarAutomationName.Should().Be("HistoryCalendarNameFormat(Program old r1)");
        program.ResultsAutomationName.Should().Be("HistoryResultsNameFormat(Program old r1)");
        program.CalendarAutomationId.Should().Be($"HistoryCalendar_{program.EnrollmentId}");
        program.ResultsAutomationId.Should().Be($"HistoryResults_{program.EnrollmentId}");
    }

    [TestMethod]
    public void OpenAchievements_NavigatesToTheBadgeGrid()
    {
        Create().OpenAchievementsCommand.Execute(null);

        _navigation.Navigations.Should().ContainSingle().Which.Should().Be((typeof(AchievementsViewModel), (object?)null));
    }

    [TestMethod]
    public void OpenStats_NavigatesToStatistics()
    {
        Create().OpenStatsCommand.Execute(null);

        _navigation.Navigations.Should().ContainSingle().Which.Should().Be((typeof(StatsViewModel), (object?)null));
    }

    [TestMethod]
    public async Task ProgramAddedLater_ShowsTheNote()
    {
        var start = _today.AddDays(-100);
        await _repository.AddFinishedEnrollmentAsync("old", 1, "t", start, start.AddDays(6), [new(0, 0, start), new(1, 0, start.AddDays(1))]);
        var viewModel = Create();

        await viewModel.LoadAsync();

        var program = viewModel.Programs.Single();
        program.IsAddedLater.Should().BeTrue();
        program.Status.Should().Be(HistoryStatus.Finished);
        program.AutomationName.Should().Contain("HistoryAddedLater");
    }

    [TestMethod]
    public async Task ProgramCaughtUpThenCrossedLive_HasNoNote()
    {
        var enrollment = await _repository.EnrollAsync("new", 1, "t", _today.AddDays(-1));
        await _repository.BackfillAsync(enrollment.Id, [new(0, 0, _today.AddDays(-1))]);
        await _repository.CrossSessionAsync(enrollment.Id, 1, 0, _today);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Single().IsAddedLater.Should().BeFalse();
    }

    [TestMethod]
    public async Task ActiveProgramAllCaughtUp_HasNoNote()
    {
        var enrollment = await _repository.EnrollAsync("new", 1, "t", _today.AddDays(-2));
        await _repository.BackfillAsync(enrollment.Id, [new(0, 0, _today.AddDays(-2)), new(1, 0, _today.AddDays(-1))]);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Single().IsAddedLater.Should().BeFalse();
    }

    [TestMethod]
    public async Task ProgramWithNothingCrossed_HasNoNote()
    {
        await _repository.EnrollAsync("new", 1, "t", _today);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Single().IsAddedLater.Should().BeFalse();
    }

    [TestMethod]
    public async Task AddFinished_Confirmed_StoresTheProgram()
    {
        var program = (await _catalog.GetProgramAsync("old"))!;
        _finishedDialog.Result = new(program, program.Tracks[0], _today.AddDays(-60), _today.AddDays(-54));
        var viewModel = Create();

        await viewModel.AddFinishedCommand.ExecuteAsync(null);

        var stored = (await _repository.GetAllEnrollmentsAsync()).Should().ContainSingle().Subject;
        stored.ProgramId.Should().Be("old");
        stored.EndReason.Should().Be(EnrollmentEndReason.Finished);
        _dialogs.Shown.Should().BeEmpty();
        viewModel.ShowAddedNotice.Should().BeTrue();
        viewModel.AddedNotice.Should().Be("FinishedProgramAddedFormat(Program old r1)");
        viewModel.Programs.Should().ContainSingle(p => p.EnrollmentId == stored.Id);
    }

    [TestMethod]
    public async Task AddFinished_FreeWithARunningProgram_SaysWhereItWent()
    {
        _entitlements.IsPro = false;
        await _repository.EnrollAsync("new", 1, "t", _today);
        var program = (await _catalog.GetProgramAsync("old"))!;
        _finishedDialog.Result = new(program, program.Tracks[0], _today.AddDays(-60), _today.AddDays(-54));
        var viewModel = Create();

        await viewModel.AddFinishedCommand.ExecuteAsync(null);

        viewModel.AddedNotice.Should().Be("FinishedProgramAddedProFormat(Program old r1)");
        viewModel.ShowGate.Should().BeTrue();
    }

    [TestMethod]
    public async Task AddFinished_SameAgain_SaysItIsAlreadyThere()
    {
        var program = (await _catalog.GetProgramAsync("old"))!;
        _finishedDialog.Result = new(program, program.Tracks[0], _today.AddDays(-60), _today.AddDays(-54));
        var viewModel = Create();
        await viewModel.AddFinishedCommand.ExecuteAsync(null);

        await viewModel.AddFinishedCommand.ExecuteAsync(null);

        (await _repository.GetAllEnrollmentsAsync()).Should().ContainSingle();
        _dialogs.Shown.Should().ContainSingle().Which.Title.Should().Be("FinishedProgramDuplicateTitle");
    }

    [TestMethod]
    public async Task AddFinished_Cancelled_StoresNothing()
    {
        var viewModel = Create();

        await viewModel.AddFinishedCommand.ExecuteAsync(null);

        _finishedDialog.Shown.Should().Be(1);
        (await _repository.GetAllEnrollmentsAsync()).Should().BeEmpty();
    }

    [TestMethod]
    public async Task AddFinished_Fails_ShowsAnError()
    {
        var program = (await _catalog.GetProgramAsync("old"))!;
        _finishedDialog.Result = new(program, program.Tracks[0], _today, _today.AddDays(1));
        var viewModel = Create();

        await viewModel.AddFinishedCommand.ExecuteAsync(null);

        _dialogs.Shown.Should().ContainSingle().Which.Title.Should().Be("FinishedProgramFailedTitle");
    }

    [TestMethod]
    public async Task Programs_StoppedBeforeItStarted_ShowsOnlyTheDayItStopped()
    {
        var enrollment = await _repository.EnrollAsync("new", 1, "t", _today.AddDays(3));
        await _repository.EndEnrollmentAsync(enrollment.Id, EnrollmentEndReason.Abandoned);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Programs.Should().ContainSingle().Which.DatesText.Should().Be("11/21/2026");
    }

    private HistoryViewModel Create()
    {
        _service = TestEnrollments.Create(_repository, _catalog, _messenger, _settings, _entitlements);
        return new(
            _service,
            _catalog,
            _entitlements,
            _navigation,
            _navigator,
            _messenger,
            new FakeStringLocalizer(),
            _time,
            _finishedDialog,
            _dialogs,
            _confirmation,
            NullLogger<HistoryViewModel>.Instance);
    }
}
