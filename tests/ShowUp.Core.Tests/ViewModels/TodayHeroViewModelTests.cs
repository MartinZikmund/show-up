using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Catalog;
using ShowUp.Core.Marking;
using ShowUp.Core.Messages;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.Tracking;
using ShowUp.Core.ViewModels;
using ShowUp.Services.Dialogs;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class TodayHeroViewModelTests
{
    private static readonly DateOnly _today = new(2026, 11, 21);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 0, 0, 0, TimeSpan.Zero));
    private readonly FakeTrackingRepository _repository;
    private readonly FakeAppPreferences _preferences = new() { CrossOffStyle = CrossOffStyle.AutoMarker, CrossMomentMode = CrossMomentMode.Never };
    private readonly RecordingJournalDialogs _journalDialogs = new();
    private readonly StubJournalService _journal = new();
    private readonly FakeConfirmationDialogService _confirmation = new();
    private readonly ShowUp.Core.Tests.Entitlements.RecordingLauncher _launcher = new();
    private readonly ShowUp.Core.Tests.Entitlements.FakeEntitlementService _entitlements = new() { IsPro = true };
    private readonly WeakReferenceMessenger _messenger = new();
    private ActiveEnrollmentService? _service;

    public TodayHeroViewModelTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _repository = new(_time);
    }

    [TestMethod]
    public async Task Hero_NoProgram_IsNull()
    {
        var viewModel = CreateViewModel(new FakeCatalogService());

        await viewModel.LoadAsync();

        viewModel.Hero.Should().BeNull();
        viewModel.OtherPrograms.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Hero_OneSession_IsReady()
    {
        var hero = (await LoadAsync(_today, "run", "run")).Hero!;

        hero.State.Should().Be(HeroState.Ready);
        hero.Title.Should().Be("Run");
        hero.DayText.Should().Be("TodayDayFormat(1,2)");
        hero.DurationText.Should().Be("TodayDurationFormat(30)");
        hero.ProgressText.Should().BeEmpty();
        hero.AccentColor.Should().Be("#000000");
        hero.PhotoKey.Should().Be("jump", "a cardio program without its own photo");
        hero.CrossCommand.CanExecute(null).Should().BeTrue();
        hero.UndoCommand.CanExecute(null).Should().BeFalse();
    }

    [TestMethod]
    public async Task Hero_OnABreak_WaitsUntilImBack()
    {
        var viewModel = await LoadAsync(_today, "run", "run");
        await _service!.TakeBreakAsync(_today, null);
        await viewModel.RefreshAsync();
        var hero = viewModel.Hero!;
        hero.State.Should().Be(HeroState.OnBreak);
        hero.Title.Should().Be("BreakTitle");
        hero.DayText.Should().Be("BreakDayFormat(1)");
        hero.CrossCommand.CanExecute(null).Should().BeFalse();

        await hero.EndBreakCommand.ExecuteAsync(null);

        hero.State.Should().Be(HeroState.Ready);
    }

    [TestMethod]
    public async Task Hero_FirstOfTwoDone_OffersTheSecond()
    {
        var hero = (await LoadAsync(_today, "run+abs")).Hero!;

        await hero.CrossCommand.ExecuteAsync(null);

        hero.State.Should().Be(HeroState.PartlyDone);
        hero.ProgressText.Should().Be("TodayProgressFormat(1,2)");
        hero.Title.Should().Be("Abs");
        hero.CrossCommand.CanExecute(null).Should().BeTrue();
        hero.UndoCommand.CanExecute(null).Should().BeTrue();
    }

    [TestMethod]
    public async Task Hero_AllDone_NamesWhatWasDone()
    {
        var hero = (await LoadAsync(_today, "run+abs", "run")).Hero!;

        await hero.CrossCommand.ExecuteAsync(null);
        await hero.CrossCommand.ExecuteAsync(null);

        hero.State.Should().Be(HeroState.Done);
        hero.Title.Should().Be("Run + Abs");
        hero.DurationText.Should().Be("TodayDurationFormat(45)");
        hero.Streak.Should().Be(1);
        hero.CrossCommand.CanExecute(null).Should().BeFalse();
    }

    [TestMethod]
    public async Task Hero_OnlyOptionalLeft_IsDone()
    {
        var hero = (await LoadAsync(_today, "abs?+run")).Hero!;
        hero.Title.Should().Be("Run", "the required one comes first");

        await hero.CrossCommand.ExecuteAsync(null);

        hero.State.Should().Be(HeroState.Done);
        hero.Title.Should().Be("Run");
        hero.OptionalText.Should().Be("TodayCrossOffFormat(Abs)");
        hero.CrossCommand.CanExecute(null).Should().BeTrue("the optional one can still be crossed");
    }

    [TestMethod]
    public async Task Hero_RestDay_IsRest()
    {
        var hero = (await LoadAsync(_today, "rest", "run")).Hero!;

        hero.State.Should().Be(HeroState.Rest);
        hero.Title.Should().Be("TodayRestDayTitle");
        hero.MessageText.Should().Be("TodayRestDayMessage");
    }

    [TestMethod]
    public async Task Hero_NotStarted_IsOffSchedule()
    {
        var hero = (await LoadAsync(_today.AddDays(3), "run")).Hero!;

        hero.State.Should().Be(HeroState.OffSchedule);
        hero.Title.Should().Be("TodayOffScheduleTitle");
        hero.CrossCommand.CanExecute(null).Should().BeFalse();
    }

    [TestMethod]
    public async Task Hero_ReadOnlyProgram_CannotCross()
    {
        var (viewModel, p, q) = await LoadTwoAsync();
        await _service!.SetPrimaryAsync(p);
        await _service.SelectAsync(q);
        _entitlements.SetPro(false);
        await viewModel.RefreshAsync();

        var readOnly = viewModel.Hero!;
        readOnly.EnrollmentId.Should().Be(q);
        readOnly.State.Should().Be(HeroState.ReadOnly);
        readOnly.MessageText.Should().Be("ProgramReadOnlyMessage");
        readOnly.CrossCommand.CanExecute(null).Should().BeFalse();
        readOnly.UndoCommand.CanExecute(null).Should().BeFalse();
    }

    [TestMethod]
    public async Task ToGo_CountsOnlyTodayAndLater()
    {
        // Day 1 is missed, day 3 is today, day 4 rests, day 5 is optional
        var hero = (await LoadAsync(_today.AddDays(-2), "run", "rest", "run", "rest", "abs?", "run")).Hero!;
        hero.ToGoText.Should().Be("TodayToGo_Other(2)");

        await hero.CrossCommand.ExecuteAsync(null);

        hero.ToGoText.Should().Be("TodayToGo_One(1)");
    }

    [TestMethod]
    public async Task ToGo_LastDayDone_IsEmpty()
    {
        var hero = (await LoadAsync(_today, "run")).Hero!;

        await hero.CrossCommand.ExecuteAsync(null);

        hero.ToGoText.Should().BeEmpty();
    }

    [TestMethod]
    public async Task LastTime_NeverLogged_IsEmpty()
    {
        var hero = (await LoadAsync(_today, "run")).Hero!;

        hero.LastTimeText.Should().BeEmpty();
        hero.ResultText.Should().BeEmpty();
    }

    [TestMethod]
    public async Task LastTime_LoggedBefore_ShowsTheLatest()
    {
        _journal.Headlines = [Reps(0, "run", 10), Reps(1, "run", 12), Reps(1, "abs", 99)];

        var hero = (await LoadAsync(_today.AddDays(-2), "run", "run", "run")).Hero!;

        hero.LastTimeText.Should().Be("TodayLastTimeFormat(12)");
    }

    [TestMethod]
    public async Task ResultLogged_UpdatesTheHero()
    {
        var viewModel = await LoadAsync(_today, "run");
        await viewModel.Hero!.CrossCommand.ExecuteAsync(null);

        _journal.Headlines = [Reps(0, "run", 14)];
        _messenger.Send(new JournalChangedMessage());

        viewModel.Hero.ResultText.Should().Be("14");
        viewModel.Hero.LastTimeText.Should().BeEmpty("today's own result isn't last time");
    }

    [TestMethod]
    public async Task Hero_SeveralPrograms_ShowsTheSelectedOne()
    {
        var (viewModel, p, q) = await LoadTwoAsync();
        viewModel.Hero!.EnrollmentId.Should().Be(q, "the newest one is selected");

        await _service!.SelectAsync(p);
        await viewModel.RefreshAsync();

        viewModel.Hero!.EnrollmentId.Should().Be(p);
        viewModel.OtherPrograms.Select(o => o.EnrollmentId).Should().Equal(q);
    }

    [TestMethod]
    public async Task Refresh_SameProgram_KeepsTheHero()
    {
        var viewModel = await LoadAsync(_today, "run");
        var hero = viewModel.Hero;

        await viewModel.RefreshAsync();

        viewModel.Hero.Should().BeSameAs(hero, "a new one would cut its animation short");
    }

    [TestMethod]
    public async Task Undo_AsksFirst()
    {
        var hero = (await LoadAsync(_today, "run+abs")).Hero!;
        await hero.CrossCommand.ExecuteAsync(null);
        await hero.CrossCommand.ExecuteAsync(null);

        _confirmation.Result = ConfirmationResult.Denied;
        await hero.UndoCommand.ExecuteAsync(null);
        hero.State.Should().Be(HeroState.Done);

        _confirmation.Result = ConfirmationResult.Confirmed;
        await hero.UndoCommand.ExecuteAsync(null);

        hero.State.Should().Be(HeroState.PartlyDone);
        hero.Title.Should().Be("Abs", "the last one crossed goes first");
    }

    [TestMethod]
    public async Task Undo_RequiredCrossedBeforeOptional_TakesTheLatestByTime()
    {
        var hero = (await LoadAsync(_today, "abs?+run")).Hero!;
        await hero.CrossCommand.ExecuteAsync(null);
        _time.Advance(TimeSpan.FromMinutes(5));
        await hero.CrossCommand.ExecuteAsync(null);

        await hero.UndoCommand.ExecuteAsync(null);

        hero.State.Should().Be(HeroState.Done, "the run is still crossed");
        hero.OptionalText.Should().Be("TodayCrossOffFormat(Abs)");
    }

    [TestMethod]
    public async Task Undo_ReadOnlyProgram_IsNotOffered()
    {
        var (viewModel, p, q) = await LoadTwoAsync();
        await viewModel.Hero!.CrossCommand.ExecuteAsync(null);
        viewModel.Hero.CanUndo.Should().BeTrue();

        await _service!.SetPrimaryAsync(p);
        await _service.SelectAsync(q);
        _entitlements.SetPro(false);
        await viewModel.RefreshAsync();

        viewModel.Hero!.CanUndo.Should().BeFalse();
    }

    [TestMethod]
    public async Task ResultText_SecondWorkoutStillOpen_IsEmpty()
    {
        _journal.Headlines = [Reps(0, "run", 14)];
        var hero = (await LoadAsync(_today, "run+abs")).Hero!;

        await hero.CrossCommand.ExecuteAsync(null);

        hero.ResultText.Should().BeEmpty("it would read as the result of the workout named beside it");
    }

    [TestMethod]
    public async Task Switch_TwoOpen_CrossesTheOtherOneFirst()
    {
        var hero = (await LoadAsync(_today, "run+abs")).Hero!;
        hero.SwitchText.Should().Be("TodaySwitchFormat(Abs)");

        hero.SwitchCommand.Execute(null);
        hero.Title.Should().Be("Abs");
        hero.SwitchText.Should().Be("TodaySwitchFormat(Run)");
        await hero.CrossCommand.ExecuteAsync(null);

        hero.State.Should().Be(HeroState.PartlyDone);
        hero.Title.Should().Be("Run", "the abs are done");
        hero.SwitchText.Should().BeEmpty();
        hero.SwitchCommand.CanExecute(null).Should().BeFalse();
    }

    [TestMethod]
    public async Task Switch_ThenRefresh_KeepsTheChoice()
    {
        var viewModel = await LoadAsync(_today, "run+abs");
        viewModel.Hero!.SwitchCommand.Execute(null);

        await viewModel.RefreshAsync();

        viewModel.Hero.Title.Should().Be("Abs");
    }

    [TestMethod]
    public async Task Switch_NextDay_StartsWithTheFirstAgain()
    {
        var viewModel = await LoadAsync(_today, "run+abs", "run+abs");
        viewModel.Hero!.SwitchCommand.Execute(null);

        _time.Advance(TimeSpan.FromDays(1));
        await viewModel.RefreshAsync();

        viewModel.Hero.Title.Should().Be("Run");
    }

    [TestMethod]
    public async Task Offers_OnlyTheWorkoutOnThePhoto()
    {
        var hero = (await LoadAsync(_today, "run+abs")).Hero!;
        var run = Info(hero);

        hero.Offers(run).Should().BeTrue();
        hero.Offers(run with { SessionIndex = 1 }).Should().BeFalse();
        hero.Offers(run with { EnrollmentId = Guid.NewGuid() }).Should().BeFalse();
    }

    [TestMethod]
    public async Task Offers_CrossedOnAnotherDevice_IsOver()
    {
        var viewModel = await LoadAsync(_today, "run+abs");
        var run = Info(viewModel.Hero!);

        await _repository.CrossSessionAsync(run.EnrollmentId, 0, 0, _today, null);
        await viewModel.RefreshAsync();

        viewModel.Hero!.Offers(run).Should().BeFalse("the ink would be lost: that workout has its cross");
    }

    [TestMethod]
    public async Task Offers_AfterMidnight_IsOver()
    {
        var viewModel = await LoadAsync(_today, "run", "run");
        var yesterday = Info(viewModel.Hero!);

        _time.Advance(TimeSpan.FromDays(1));
        await viewModel.RefreshAsync();

        viewModel.Hero!.Offers(yesterday).Should().BeFalse("the photo shows the new day");
    }

    [TestMethod]
    public async Task LogResults_WorkoutHasMetrics_OpensTheDialog()
    {
        var hero = (await LoadAsync(_today, "run+fit")).Hero!;
        await hero.CrossCommand.ExecuteAsync(null);
        hero.LogResultsCommand.CanExecute(null).Should().BeFalse("a run logs nothing");

        await hero.CrossCommand.ExecuteAsync(null);
        await hero.LogResultsCommand.ExecuteAsync(null);

        _journalDialogs.Calls.Should().Equal("results:0:1");
    }

    [TestMethod]
    public async Task Watch_NextWorkoutHasAStream_OpensIt()
    {
        var hero = (await LoadAsync(_today, "run+abs")).Hero!;
        hero.WatchCommand.CanExecute(null).Should().BeFalse();

        await hero.CrossCommand.ExecuteAsync(null);
        await hero.WatchCommand.ExecuteAsync(null);

        _launcher.Launched.Should().Equal(new Uri("https://watch.example/abs"));
    }

    private static CrossMomentInfo Info(TodayHeroViewModel hero) =>
        new(hero.Program.DayNumber ?? 0, 2, "Run", 0, 1, 1, 1, 2, 1) { EnrollmentId = hero.EnrollmentId, IsToday = true };

    private static HeadlineResult Reps(int day, string workout, int value) =>
        new(day, 0, workout, MetricUnit.Reps, new MetricValue(value));

    private async Task<TodayViewModel> LoadAsync(DateOnly start, params string[] days)
    {
        var viewModel = CreateViewModel(new FakeCatalogService(TestCatalog.Program("p", 1, days)));
        await _repository.EnrollAsync("p", 1, "t", start);
        await viewModel.LoadAsync();
        return viewModel;
    }

    private async Task<(TodayViewModel ViewModel, Guid P, Guid Q)> LoadTwoAsync()
    {
        var viewModel = CreateViewModel(new FakeCatalogService(TestCatalog.Program("p", 1, "run"), TestCatalog.Program("q", 1, "run+abs")));
        var p = (await _repository.EnrollAsync("p", 1, "t", _today)).Id;
        _time.Advance(TimeSpan.FromSeconds(1));
        var q = (await _repository.EnrollAsync("q", 1, "t", _today)).Id;
        await viewModel.LoadAsync();
        return (viewModel, p, q);
    }

    private TodayViewModel CreateViewModel(FakeCatalogService catalog)
    {
        var service = _service = TestEnrollments.Create(_repository, catalog, _messenger, new FakeSyncedSettings(), _entitlements);
        return new(
            new FakeStringLocalizer(),
            service,
            new ScheduleQuery(service, catalog),
            catalog,
            _time,
            _messenger,
            new CrossingCoordinator(_preferences, new FakeCrossMoment(), new FakeMarkingFeedback(), service, _journal, _journalDialogs, new ShowUp.Core.Tests.Achievements.FakeAchievementService(), NullLogger<CrossingCoordinator>.Instance),
            _confirmation,
            new FakeBonusWorkoutDialog(),
            new FakeSectionNavigator(),
            _journalDialogs,
            _journal,
            _preferences,
            new RecordingNavigationService(),
            _launcher,
            NullLogger<TodayViewModel>.Instance);
    }
}
