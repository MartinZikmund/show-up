using System.Globalization;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ShowUp.Core.Catalog;
using ShowUp.Core.Marking;
using ShowUp.Core.Messages;
using ShowUp.Core.Navigation;
using ShowUp.Core.Services;
using ShowUp.Core.Storage;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.Tracking;
using ShowUp.Core.ViewModels;
using ShowUp.Services.Dialogs;
using ShowUp.Services.Settings;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class ProgramCalendarViewModelTests
{
    private static readonly DateOnly _today = new(2026, 11, 21);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeTrackingRepository _repository;
    private readonly FakeAppPreferences _preferences = new() { CrossOffStyle = CrossOffStyle.AutoMarker, CrossMomentMode = CrossMomentMode.Never };
    private readonly RecordingJournalDialogs _journalDialogs = new();
    private readonly StubJournalService _journal = new();
    private readonly WeakReferenceMessenger _messenger = new();
    private readonly RecordingNavigationService _navigation = new();
    private readonly FakeCrossMoment _crossMoment = new();
    private readonly FakeConfirmationDialogService _confirmation = new();
    private readonly FakeCalendarPrompts _prompts = new();
    private readonly FakeBonusWorkoutDialog _bonusDialog = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly FakeSectionNavigator _navigator = new();
    private ActiveEnrollmentService? _service;
    private CountingEnrollmentService? _counting;
    private Guid _enrollmentId;
    private readonly FakeSyncedSettings _settings = new();
    private FakeSyncFreshness? _freshness;
    private readonly FakeAppPreferences _selection = new();
    private readonly ShowUp.Core.Tests.Entitlements.FakeEntitlementService _entitlements = new() { IsPro = true };

    public ProgramCalendarViewModelTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _repository = new(_time);
    }

    [TestMethod]
    public async Task CrossNext_FutureDay_DoesNotWrite()
    {
        var viewModel = await LoadAsync(_today, "run", "run", "run");
        var future = Day(viewModel, 2);

        await viewModel.CrossNextCommand.ExecuteAsync(future);

        _repository.Crosses.Should().BeEmpty();
        future.ShakeRequested.Should().BeTrue();
        future.LockReason.Should().Be($"CalendarLockedUntilFormat({_today.AddDays(2):d})");
    }

    [TestMethod]
    public async Task Day_WithAHeadlineResult_ShowsIt()
    {
        _journal.Headlines = [new(0, 0, "run", MetricUnit.Duration, new(640))];

        var viewModel = await LoadAsync(_today, "run", "run");

        Day(viewModel, 0).ResultText.Should().Be("10:40");
        Day(viewModel, 0).AutomationName.Should().Contain("10:40");
        Day(viewModel, 1).ResultText.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Day_ResultLoggedLater_ShowsIt()
    {
        var viewModel = await LoadAsync(_today, "run");
        _journal.Headlines = [new(0, 0, "run", MetricUnit.Duration, new(640))];

        _messenger.Send(new JournalChangedMessage());

        Day(viewModel, 0).ResultText.Should().Be("10:40");
    }

    [TestMethod]
    public async Task Day_Any_HasTheProgramsColour()
    {
        var viewModel = await LoadAsync(_today, "run");

        Day(viewModel, 0).AccentColor.Should().Be(TestCatalog.Program("p", 1, "run").AccentColor);
    }

    [TestMethod]
    public async Task Caption_MissedDay_SaysMissedInsteadOfTheWorkout()
    {
        var viewModel = await LoadAsync(_today.AddDays(-3), "run", "run", "run", "run");

        Day(viewModel, 0).Caption.Should().Be("CalendarMissed");
        Day(viewModel, 3).Caption.Should().Be(Day(viewModel, 3).Title);
    }

    [TestMethod]
    public async Task CrossNext_TwoSessionDay_FirstTapDrawsOneStroke()
    {
        var viewModel = await LoadAsync(_today, "run+abs");
        var day = Day(viewModel, 0);

        await viewModel.CrossNextCommand.ExecuteAsync(day);

        _repository.Crosses.Should().ContainSingle().Which.Session.Should().Be(0);
        day.MarkStrokes.Should().Be(1);
        day.IsComplete.Should().BeFalse();
    }

    [TestMethod]
    public async Task CrossNext_DoubleTap_CrossesOnce()
    {
        var viewModel = await LoadAsync(_today, "run+abs");
        var day = Day(viewModel, 0);
        _repository.CrossGate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = viewModel.CrossNextCommand.ExecuteAsync(day);
        var second = viewModel.CrossNextCommand.ExecuteAsync(day);
        _repository.CrossGate.SetResult();
        await Task.WhenAll(first, second);

        _repository.Crosses.Should().ContainSingle();
    }

    [TestMethod]
    public async Task CrossNext_AfterShift_MapsToShiftedDay()
    {
        var viewModel = await LoadAsync(_today.AddDays(-5), "run", "run", "run");
        await _service!.ShiftAsync(_enrollmentId, _today.AddDays(-4), 2);
        await viewModel.RefreshAsync();
        var day = Day(viewModel, 1);

        await viewModel.CrossNextCommand.ExecuteAsync(day);

        day.Date.Should().Be(_today.AddDays(-2));
        _repository.Crosses.Should().ContainSingle().Which.Date.Should().Be(_today.AddDays(-2));
    }

    [TestMethod]
    public async Task Load_TodayPastMidnight_RefreshesIsToday()
    {
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 21, 23, 59, 0, TimeSpan.Zero));
        var viewModel = await LoadAsync(_today.AddDays(-1), "run", "run", "run");

        _time.Advance(TimeSpan.FromMinutes(2));

        Day(viewModel, 1).IsToday.Should().BeFalse();
        Day(viewModel, 2).IsToday.Should().BeTrue();
        Day(viewModel, 2).IsFuture.Should().BeFalse();
    }

    [TestMethod]
    public async Task Load_NoEnrollment_HasEnrollmentFalse()
    {
        var viewModel = CreateViewModel(new FakeCatalogService());

        await viewModel.LoadAsync();

        viewModel.HasEnrollment.Should().BeFalse();
        viewModel.ShowEmptyState.Should().BeTrue();
        viewModel.Weeks.Should().BeEmpty();
    }

    [TestMethod]
    public async Task CurrentWeekIndex_TodayInSecondWeek_PointsAtIt()
    {
        var viewModel = await LoadAsync(_today.AddDays(-9), [.. Enumerable.Repeat("run", 20)]);

        viewModel.CurrentWeekIndex.Should().Be(1);
    }

    [TestMethod]
    public async Task CurrentWeekIndex_ProgramStartsInFuture_IsFirstWeek()
    {
        var viewModel = await LoadAsync(_today.AddDays(5), [.. Enumerable.Repeat("run", 20)]);

        viewModel.CurrentWeekIndex.Should().Be(0);
    }

    [TestMethod]
    public async Task CurrentWeekIndex_ProgramAlreadyOver_IsLastWeek()
    {
        var viewModel = await LoadAsync(_today.AddDays(-30), [.. Enumerable.Repeat("run", 9)]);

        viewModel.CurrentWeekIndex.Should().Be(1);
    }

    [TestMethod]
    public async Task Load_FirstTime_ShowsTheCurrentWeek()
    {
        var viewModel = await LoadAsync(_today.AddDays(-8), [.. Enumerable.Repeat("run", 21)]);

        viewModel.ViewMode.Should().Be(CalendarViewMode.Week);
        viewModel.ShownWeekIndex.Should().Be(1);
        viewModel.ShownWeek.Should().BeSameAs(viewModel.Weeks[1]);
        viewModel.Weeks.Select(w => w.IsShown).Should().Equal(false, true, false);
    }

    [TestMethod]
    public async Task ViewMode_Changed_IsRemembered()
    {
        var viewModel = await LoadAsync(_today, "run");

        viewModel.ViewMode = CalendarViewMode.Calendar;

        _preferences.CalendarViewMode.Should().Be(CalendarViewMode.Calendar);
        CreateViewModel(new FakeCatalogService()).ViewMode.Should().Be(CalendarViewMode.Calendar);
    }

    [TestMethod]
    public async Task OpenWeek_FromTheCalendar_SwitchesToThatWeek()
    {
        _preferences.CalendarViewMode = CalendarViewMode.Calendar;
        var viewModel = await LoadAsync(_today, [.. Enumerable.Repeat("run", 21)]);

        viewModel.OpenWeekCommand.Execute(viewModel.Weeks[2]);

        viewModel.ViewMode.Should().Be(CalendarViewMode.Week);
        viewModel.ShownWeekIndex.Should().Be(2);
        _preferences.CalendarViewMode.Should().Be(CalendarViewMode.Week);
    }

    [TestMethod]
    public async Task PreviousWeek_OnTheFirstWeek_IsDisabled()
    {
        var viewModel = await LoadAsync(_today, [.. Enumerable.Repeat("run", 14)]);
        viewModel.PreviousWeekCommand.CanExecute(null).Should().BeFalse();

        viewModel.NextWeekCommand.Execute(null);

        viewModel.ShownWeekIndex.Should().Be(1);
        viewModel.PreviousWeekCommand.CanExecute(null).Should().BeTrue();
        viewModel.NextWeekCommand.CanExecute(null).Should().BeFalse();
    }

    [TestMethod]
    public async Task Refresh_WhileLookingAtAnotherWeek_StaysThere()
    {
        var viewModel = await LoadAsync(_today, [.. Enumerable.Repeat("run", 21)]);
        viewModel.OpenWeekCommand.Execute(viewModel.Weeks[2]);

        await viewModel.RefreshAsync();

        viewModel.ShownWeekIndex.Should().Be(2);
    }

    [TestMethod]
    public async Task Refresh_ANewWeekStarted_MovesAlongWithIt()
    {
        var viewModel = await LoadAsync(_today.AddDays(-6), [.. Enumerable.Repeat("run", 21)]);
        viewModel.ShownWeekIndex.Should().Be(0);

        _time.Advance(TimeSpan.FromDays(1));
        await viewModel.RefreshAsync();

        viewModel.ShownWeekIndex.Should().Be(1);
    }

    [TestMethod]
    public async Task SwitchProgram_ShowsThatProgramsCurrentWeek()
    {
        var (viewModel, p, _) = await LoadTwoAsync(pDays: 21, pStartedDaysAgo: 8);
        viewModel.ShownWeekIndex.Should().Be(0);

        await viewModel.SelectProgramAsync(viewModel.Programs.Single(o => o.Id == p));

        viewModel.ShownWeekIndex.Should().Be(1);
        viewModel.ShownWeek.Should().BeSameAs(viewModel.Weeks[1]);
    }

    [TestMethod]
    public async Task WeekdayHeaders_NoShift_StartOnTheProgramsFirstWeekday()
    {
        var viewModel = await LoadAsync(_today, [.. Enumerable.Repeat("run", 9)]);

        viewModel.WeekdayHeaders.Should().HaveCount(7);
        viewModel.WeekdayHeaders[0].Should().Be(CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames[(int)_today.DayOfWeek]);
    }

    [TestMethod]
    public async Task WeekdayHeaders_ShiftedProgram_AreEmpty()
    {
        _prompts.ShiftDays = 3;
        var viewModel = await LoadAsync(_today.AddDays(-1), [.. Enumerable.Repeat("run", 9)]);

        await viewModel.ShiftScheduleCommand.ExecuteAsync(null);

        viewModel.WeekdayHeaders.Should().BeEmpty();
    }

    [TestMethod]
    public async Task DoneText_IgnoresRestAndOptional()
    {
        var viewModel = await LoadAsync(_today, "run", "rest", "abs?", "run");

        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));

        viewModel.Weeks[0].DoneText.Should().Be("CalendarDoneFormat(1,2)");
        viewModel.Weeks[0].PhaseDoneText.Should().Be("CalendarDoneFormat(1,2)");
        viewModel.DoneText.Should().Be("CalendarDoneFormat(1,2)");
        viewModel.Weeks[0].TrainingDays.Select(d => d.DayIndex).Should().Equal(0, 3);
    }

    [TestMethod]
    public async Task PhaseDoneText_NextPhaseHasNoHeader_CountsOnlyItsOwnDays()
    {
        static ProgramPhase Phase(string name) => new(name, [new ScheduleWeek([new ScheduleDay([new ScheduledSession("run")])])]);
        var program = TestCatalog.Program("p", 1, "run") with
        {
            Tracks = [new ProgramTrack("t", "Track", [Phase("Base"), Phase("CalendarWeekFormat(2)")])],
        };
        var viewModel = CreateViewModel(new FakeCatalogService(program));
        await _repository.EnrollAsync("p", 1, "t", _today);

        await viewModel.LoadAsync();

        viewModel.Weeks.Select(w => w.PhaseDoneText).Should().Equal("CalendarDoneFormat(0,1)", "");
    }

    [TestMethod]
    public async Task DoneText_WeekOfRest_IsEmpty()
    {
        var viewModel = await LoadAsync(_today, "rest", "rest");

        viewModel.Weeks[0].DoneText.Should().BeEmpty();
    }

    [TestMethod]
    public async Task WeekdayLabel_Today_SaysToday()
    {
        var viewModel = await LoadAsync(_today, "run", "run");

        Day(viewModel, 0).WeekdayLabel.Should().Be("CalendarTodayLabel");
        Day(viewModel, 1).WeekdayLabel.Should().Be(CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames[(int)_today.AddDays(1).DayOfWeek]);
    }

    [TestMethod]
    public void CurrentWeekIndex_NoEnrollment_IsZero()
    {
        CreateViewModel(new FakeCatalogService()).CurrentWeekIndex.Should().Be(0);
    }

    [TestMethod]
    public async Task Load_Enrollment_GroupsDaysIntoProgramWeeks()
    {
        var viewModel = await LoadAsync(_today, [.. Enumerable.Repeat("run", 9)]);

        viewModel.Weeks.Select(w => w.Days.Count).Should().Equal(7, 2);
        viewModel.Weeks[0].IsPhaseStart.Should().BeTrue();
        viewModel.Weeks[1].IsPhaseStart.Should().BeFalse();
        viewModel.Weeks[1].Days[0].DayNumber.Should().Be(8);
    }

    [TestMethod]
    public async Task CrossNext_DrawnCross_PersistsInk()
    {
        _preferences.CrossOffStyle = CrossOffStyle.DrawYourself;
        _crossMoment.DrawResult = CrossMomentResult.Drawn("[[0,0,1,1]]");
        var viewModel = await LoadAsync(_today.AddDays(-1), "run", "run");
        var day = Day(viewModel, 0);

        await viewModel.CrossNextCommand.ExecuteAsync(day);

        _repository.Crosses.Should().ContainSingle().Which.Ink.Should().Be("[[0,0,1,1]]");
        day.Inks.Should().Equal("[[0,0,1,1]]");
        day.MarkStrokes.Should().Be(0);
    }

    [TestMethod]
    public async Task CrossNext_DrawThenDoItForMe_MomentSeedMatchesCell()
    {
        _preferences.CrossOffStyle = CrossOffStyle.DrawYourself;
        _crossMoment.DrawResult = CrossMomentResult.Auto;
        var viewModel = await LoadAsync(_today, "run");
        var day = Day(viewModel, 0);

        await viewModel.CrossNextCommand.ExecuteAsync(day);

        _crossMoment.DrawRequests.Should().ContainSingle().Which.Info.Seed.Should().Be(day.Seed);
        day.Seed.Should().NotBe(day.DayIndex);
    }

    [TestMethod]
    public async Task Seed_UncrossAndRecrossFirstSession_KeepsRemainingShape()
    {
        var viewModel = await LoadAsync(_today, "run+abs");
        var day = Day(viewModel, 0);
        await viewModel.CrossNextCommand.ExecuteAsync(day);
        _time.Advance(TimeSpan.FromMinutes(1));
        await viewModel.CrossNextCommand.ExecuteAsync(day);
        _time.Advance(TimeSpan.FromMinutes(1));
        await _service!.UncrossAsync(_enrollmentId, 0, 0);
        await viewModel.RefreshAsync();
        var seedOfRemaining = day.Seed;

        await viewModel.CrossNextCommand.ExecuteAsync(day);

        day.Seed.Should().Be(seedOfRemaining);
        day.MarkStrokes.Should().Be(2);
    }

    [TestMethod]
    public async Task CrossNext_DrawCancelled_DoesNotWrite()
    {
        _preferences.CrossOffStyle = CrossOffStyle.DrawYourself;
        _crossMoment.DrawResult = CrossMomentResult.Cancelled;
        var viewModel = await LoadAsync(_today, "run");

        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));

        _repository.Crosses.Should().BeEmpty();
    }

    [TestMethod]
    public async Task CrossNext_AutoToday_ShowsCrossMomentPerMode()
    {
        _preferences.CrossMomentMode = CrossMomentMode.OnlyToday;
        var viewModel = await LoadAsync(_today.AddDays(-1), "run", "run");

        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));
        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 1));

        _crossMoment.Shown.Should().ContainSingle().Which.DayNumber.Should().Be(2);
        viewModel.CurrentStreak.Should().Be(2);
    }

    [TestMethod]
    public async Task UncrossLast_Confirmed_UncrossesHighestSession()
    {
        var viewModel = await LoadAsync(_today, "run+abs");
        var day = Day(viewModel, 0);
        await viewModel.CrossNextCommand.ExecuteAsync(day);
        await viewModel.CrossNextCommand.ExecuteAsync(day);

        await viewModel.UncrossLastCommand.ExecuteAsync(day);

        day.MarkStrokes.Should().Be(1);
        day.Sessions.Select(s => s.IsDone).Should().Equal(true, false);
    }

    [TestMethod]
    public async Task UncrossLast_Denied_KeepsCross()
    {
        _confirmation.Result = ConfirmationResult.Denied;
        var viewModel = await LoadAsync(_today, "run");
        var day = Day(viewModel, 0);
        await viewModel.CrossNextCommand.ExecuteAsync(day);

        await viewModel.UncrossLastCommand.ExecuteAsync(day);

        day.IsComplete.Should().BeTrue();
    }

    [TestMethod]
    public async Task ShiftSchedule_DaysChosen_ShiftsFromToday()
    {
        _prompts.ShiftDays = 3;
        var viewModel = await LoadAsync(_today.AddDays(-1), "run", "run", "run");

        await viewModel.ShiftScheduleCommand.ExecuteAsync(null);

        _repository.ShiftCalls.Should().Equal((_today, 3, 3));
        Day(viewModel, 1).Date.Should().Be(_today.AddDays(3));
    }

    [TestMethod]
    public async Task UndoShift_JustShifted_PutsTheDaysBack()
    {
        _prompts.ShiftDays = 3;
        var viewModel = await LoadAsync(_today, "run", "run", "run");
        await viewModel.ShiftScheduleCommand.ExecuteAsync(null);
        viewModel.ShowShiftNotice.Should().BeTrue();
        viewModel.ShiftNotice.Should().Be("ShiftDone_Other(3)");

        await viewModel.UndoShiftCommand.ExecuteAsync(null);

        Day(viewModel, 0).Date.Should().Be(_today);
        viewModel.ShowShiftNotice.Should().BeFalse();
    }

    [TestMethod]
    public async Task ShiftNotice_AMovedDayIsCrossed_Closes()
    {
        _prompts.ShiftDays = 1;
        var viewModel = await LoadAsync(_today, "run", "run", "run");
        await viewModel.ShiftScheduleCommand.ExecuteAsync(null);
        _time.Advance(TimeSpan.FromDays(1));
        await viewModel.RefreshAsync();
        viewModel.ShowShiftNotice.Should().BeTrue();

        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));

        viewModel.ShowShiftNotice.Should().BeFalse();
    }

    [TestMethod]
    public async Task ShiftNotice_ClosedByTheUser_StaysClosed()
    {
        _prompts.ShiftDays = 1;
        var viewModel = await LoadAsync(_today, "run", "run");
        await viewModel.ShiftScheduleCommand.ExecuteAsync(null);

        viewModel.ShowShiftNotice = false;
        await viewModel.RefreshAsync();

        viewModel.ShowShiftNotice.Should().BeFalse();
    }

    [TestMethod]
    public async Task ShiftSchedule_RemoveChosen_RemovesTheLatestShift()
    {
        _prompts.ShiftDays = 2;
        var viewModel = await LoadAsync(_today, "run", "run", "run");
        await viewModel.ShiftScheduleCommand.ExecuteAsync(null);
        _prompts.RemoveShift = true;

        await viewModel.ShiftScheduleCommand.ExecuteAsync(null);

        _prompts.Offered.Earlier.Should().Equal(new ScheduleShift(_today, 2));
        _prompts.Offered.CanRemoveLatest.Should().BeTrue();
        Day(viewModel, 0).Date.Should().Be(_today);
        viewModel.ShowShiftNotice.Should().BeFalse();
    }

    [TestMethod]
    public async Task ToggleBreak_Backdated_ShowsItAndUndoTakesItBack()
    {
        var viewModel = await LoadAsync(_today.AddDays(-2), "run", "run", "run", "run");
        viewModel.BreakCommandText.Should().Be("BreakTake");
        _prompts.BreakAnswer = new(_today.AddDays(-2), null);

        await viewModel.ToggleBreakCommand.ExecuteAsync(null);

        viewModel.HasBreak.Should().BeTrue();
        viewModel.BreakCommandText.Should().Be("BreakEnd");
        viewModel.ShowShiftNotice.Should().BeTrue();
        Day(viewModel, 0).Date.Should().Be(_today.AddDays(1));
        viewModel.Weeks[0].BreakText.Should().StartWith("BreakOpenFormat(");

        await viewModel.UndoShiftCommand.ExecuteAsync(null);

        viewModel.HasBreak.Should().BeFalse();
        viewModel.ShowShiftNotice.Should().BeFalse();
        viewModel.Weeks[0].HasBreak.Should().BeFalse();
        Day(viewModel, 0).Date.Should().Be(_today.AddDays(-2));
    }

    [TestMethod]
    public async Task OpenBreak_PausesEveryDayAndHidesTheDatesToCome()
    {
        var viewModel = await LoadAsync(_today.AddDays(-2), "run", "run", "run", "run");
        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));
        _prompts.BreakAnswer = new(_today.AddDays(-1), null);

        await viewModel.ToggleBreakCommand.ExecuteAsync(null);

        viewModel.Weeks.SelectMany(w => w.Days).Should().OnlyContain(d => d.IsPaused);
        Day(viewModel, 0).DateLabel.Should().NotBeEmpty("a day that was done keeps its date");
        Day(viewModel, 1).DateLabel.Should().BeEmpty("nobody knows when it will be");
        Day(viewModel, 1).WeekdayLabel.Should().BeEmpty();
        Day(viewModel, 1).AutomationName.Should().EndWith("CalendarDayPaused");

        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 1));
        Day(viewModel, 1).LockReason.Should().Be("BreakDayLocked");

        await viewModel.ToggleBreakCommand.ExecuteAsync(null);

        viewModel.Weeks.SelectMany(w => w.Days).Should().OnlyContain(d => !d.IsPaused);
        Day(viewModel, 1).IsToday.Should().BeTrue();
    }

    [TestMethod]
    public async Task PlannedBreak_KeepsTheDatesItWillGoOnWith()
    {
        var viewModel = await LoadAsync(_today, "run", "run");
        _prompts.BreakAnswer = new(_today, _today.AddDays(2));

        await viewModel.ToggleBreakCommand.ExecuteAsync(null);

        Day(viewModel, 0).IsPaused.Should().BeTrue();
        Day(viewModel, 0).DateLabel.Should().NotBeEmpty();
        Day(viewModel, 0).WeekdayLabel.Should().NotBeEmpty();
    }

    [TestMethod]
    public async Task ToggleBreak_OnABreak_EndsItAndTheProgramGoesOnToday()
    {
        var viewModel = await LoadAsync(_today.AddDays(-2), "run", "run", "run", "run");
        _prompts.BreakAnswer = new(_today.AddDays(-2), null);
        await viewModel.ToggleBreakCommand.ExecuteAsync(null);

        await viewModel.ToggleBreakCommand.ExecuteAsync(null);

        viewModel.HasBreak.Should().BeFalse();
        Day(viewModel, 0).IsToday.Should().BeTrue();
        viewModel.Weeks[0].BreakText.Should().StartWith("BreakRangeFormat(");
    }

    [TestMethod]
    public async Task ToggleBreak_EverythingCrossed_ExplainsWithoutAsking()
    {
        var viewModel = await LoadAsync(_today, "run");
        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));

        await viewModel.ToggleBreakCommand.ExecuteAsync(null);

        _dialogs.Shown.Should().Equal("BreakUnavailableTitle");
    }

    [TestMethod]
    public async Task ShiftSchedule_OnABreak_ExplainsWithoutAsking()
    {
        var viewModel = await LoadAsync(_today, "run", "run");
        _prompts.BreakAnswer = new(_today, null);
        await viewModel.ToggleBreakCommand.ExecuteAsync(null);

        await viewModel.ShiftScheduleCommand.ExecuteAsync(null);

        _prompts.ShiftAsks.Should().Be(0);
        _dialogs.Shown.Should().Equal("BreakTitle");
    }

    [TestMethod]
    public async Task ShiftSchedule_NothingLeftToShift_ShowsMessage()
    {
        _prompts.ShiftDays = 2;
        var viewModel = await LoadAsync(_today, "run");
        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));
        _repository.FailShifts = true;

        await viewModel.ShiftScheduleCommand.ExecuteAsync(null);

        _dialogs.Shown.Should().Equal("ShiftFailedTitle");
    }

    [TestMethod]
    public void BrowsePrograms_EmptyState_NavigatesToPrograms()
    {
        var viewModel = CreateViewModel(new FakeCatalogService());

        viewModel.BrowseProgramsCommand.Execute(null);

        _navigator.Sections.Should().Equal(NavigationSection.Programs);
    }

    [TestMethod]
    public async Task CrossNext_CompleteDayWithOptionalLeft_CrossesOptional()
    {
        var viewModel = await LoadAsync(_today, "run+abs?");
        var day = Day(viewModel, 0);
        await viewModel.CrossNextCommand.ExecuteAsync(day);
        day.IsComplete.Should().BeTrue();
        day.CanCross.Should().BeTrue();

        await viewModel.CrossNextCommand.ExecuteAsync(day);

        _repository.Crosses.Select(c => c.Session).Should().Equal(0, 1);
        day.CanCross.Should().BeFalse();
        day.MarkStrokes.Should().Be(2);
    }

    [TestMethod]
    public async Task Message_ExternalCross_Refreshes()
    {
        var viewModel = await LoadAsync(_today, "run");

        await _service!.CrossAsync(_enrollmentId, 0, 0);

        Day(viewModel, 0).IsComplete.Should().BeTrue();
        viewModel.CurrentStreak.Should().Be(1);
    }

    [TestMethod]
    public async Task CrossNext_OwnWrite_RefreshesOnce()
    {
        var viewModel = await LoadAsync(_today, "run");
        _counting!.Gets = 0;

        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));

        _counting.Gets.Should().Be(1);
    }

    [TestMethod]
    public async Task RefreshIfDateChanged_NextDay_MovesToday()
    {
        var viewModel = await LoadAsync(_today, "run", "run");
        viewModel.Unload();
        _time.SetUtcNow(_time.GetUtcNow().AddDays(1));

        await viewModel.RefreshIfDateChangedAsync();

        Day(viewModel, 1).IsToday.Should().BeTrue();
    }

    [TestMethod]
    public async Task RefreshIfDateChanged_SameDay_DoesNotReload()
    {
        var viewModel = await LoadAsync(_today, "run");
        _counting!.Gets = 0;

        await viewModel.RefreshIfDateChangedAsync();

        _counting.Gets.Should().Be(0);
    }

    [TestMethod]
    public async Task LogBonus_TitleGiven_ShowsBonusOnDay()
    {
        _bonusDialog.Title = "  Evening run ";
        var viewModel = await LoadAsync(_today, "run");
        var day = Day(viewModel, 0);

        await viewModel.LogBonusCommand.ExecuteAsync(day);

        day.BonusCount.Should().Be(1);
        (await _repository.GetBonusWorkoutsAsync(_today, _today)).Should().ContainSingle().Which.Title.Should().Be("Evening run");
    }

    [TestMethod]
    public async Task LogBonus_OneBonus_IsAnnouncedWithThePluralForm()
    {
        _bonusDialog.Title = "Evening run";
        var viewModel = await LoadAsync(_today, "run");
        var day = Day(viewModel, 0);

        await viewModel.LogBonusCommand.ExecuteAsync(day);

        day.AutomationName.Should().Contain("CalendarDayBonus_One(1)");
    }

    [TestMethod]
    public async Task LogBonus_WorkoutWithMetrics_OffersItsResults()
    {
        _bonusDialog.Title = "Fit Test";
        _bonusDialog.WorkoutId = "fit";
        var viewModel = await LoadAsync(_today, "run");

        await viewModel.LogBonusCommand.ExecuteAsync(Day(viewModel, 0));

        _journalDialogs.Calls.Should().Equal("bonus:fit");
    }

    [TestMethod]
    public async Task LogBonus_WorkoutWithoutMetrics_OffersNoResults()
    {
        _bonusDialog.Title = "Run";
        _bonusDialog.WorkoutId = "run";
        var viewModel = await LoadAsync(_today, "run");

        await viewModel.LogBonusCommand.ExecuteAsync(Day(viewModel, 0));

        _journalDialogs.Calls.Should().BeEmpty();
    }

    [TestMethod]
    public async Task OpenDay_CrossedDay_ShowsTheDayDetail()
    {
        var viewModel = await LoadAsync(_today, "run");
        var day = Day(viewModel, 0);
        await viewModel.CrossNextCommand.ExecuteAsync(day);

        await viewModel.OpenDayCommand.ExecuteAsync(day);

        _journalDialogs.Calls.Should().Equal("day:0");
    }

    [TestMethod]
    public async Task OpenResults_WithEnrollment_NavigatesToTheResults()
    {
        var viewModel = await LoadAsync(_today, "fit");

        viewModel.OpenResultsCommand.Execute(null);

        _navigation.Navigations.Should().ContainSingle().Which.ViewModel.Should().Be<ProgramResultsViewModel>();
    }

    [TestMethod]
    public async Task LogBonus_FutureDay_DoesNotWrite()
    {
        _bonusDialog.Title = "Evening run";
        var viewModel = await LoadAsync(_today, "run", "run");

        await viewModel.LogBonusCommand.ExecuteAsync(Day(viewModel, 1));

        (await _repository.GetBonusWorkoutsAsync(_today, _today.AddDays(1))).Should().BeEmpty();
    }

    [TestMethod]
    public async Task UncrossLast_WriteFails_RefreshesWithoutThrowing()
    {
        var viewModel = await LoadAsync(_today, "run");
        var day = Day(viewModel, 0);
        await viewModel.CrossNextCommand.ExecuteAsync(day);
        _counting!.FailWrites = true;

        var act = () => viewModel.UncrossLastCommand.ExecuteAsync(day);

        await act.Should().NotThrowAsync();
        day.IsComplete.Should().BeTrue();
    }

    [TestMethod]
    public async Task Load_OneProgram_HidesSwitcher()
    {
        var viewModel = await LoadAsync(_today, "run");

        viewModel.ShowProgramSwitcher.Should().BeFalse();
        viewModel.SelectedProgram!.Id.Should().Be(_enrollmentId);
    }

    [TestMethod]
    public async Task SelectProgram_Other_ShowsItAndPersists()
    {
        var (viewModel, p, q) = await LoadTwoAsync();
        viewModel.ShowProgramSwitcher.Should().BeTrue();
        viewModel.ShowProgramTitle.Should().BeFalse("the switcher is the title");
        viewModel.ProgramName.Should().Be("Program q r1", "the newest one shows first");

        await viewModel.SelectProgramAsync(viewModel.Programs.Single(o => o.Id == p));

        viewModel.ProgramName.Should().Be("Program p r1");
        viewModel.Weeks.SelectMany(w => w.Days).Should().HaveCount(3);
        _selection.SelectedEnrollmentId.Should().Be(p);
    }

    [TestMethod]
    public async Task CrossNext_SelectedProgram_WritesThatEnrollment()
    {
        var (viewModel, p, _) = await LoadTwoAsync();
        await viewModel.SelectProgramAsync(viewModel.Programs.Single(o => o.Id == p));

        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));

        _repository.CrossesByEnrollment.Should().Equal((p, 0, 0));
    }

    [TestMethod]
    public async Task Lapse_ReadOnlyProgram_CrossShakesWithoutWriting()
    {
        var (viewModel, p, q) = await LoadTwoAsync();
        await _service!.SetPrimaryAsync(p);
        _entitlements.SetPro(false);
        await viewModel.RefreshAsync();
        var day = Day(viewModel, 0);

        await viewModel.CrossNextCommand.ExecuteAsync(day);

        viewModel.SelectedProgram!.Id.Should().Be(q);
        viewModel.IsReadOnly.Should().BeTrue();
        viewModel.IsEditable.Should().BeFalse();
        day.ShakeRequested.Should().BeTrue();
        day.LockReason.Should().Be("ProgramReadOnlyMessage");
        _repository.Crosses.Should().BeEmpty();
    }

    private async Task<(ProgramCalendarViewModel ViewModel, Guid P, Guid Q)> LoadTwoAsync(int pDays = 3, int pStartedDaysAgo = 0)
    {
        var viewModel = CreateViewModel(new FakeCatalogService(TestCatalog.Program("p", 1, [.. Enumerable.Repeat("run", pDays)]), TestCatalog.Program("q", 1, "abs")));
        var p = (await _repository.EnrollAsync("p", 1, "t", _today.AddDays(-pStartedDaysAgo))).Id;
        _time.Advance(TimeSpan.FromSeconds(1));
        var q = (await _repository.EnrollAsync("q", 1, "t", _today)).Id;
        await viewModel.LoadAsync();
        return (viewModel, p, q);
    }

    private static CalendarDayViewModel Day(ProgramCalendarViewModel viewModel, int index) =>
        viewModel.Weeks.SelectMany(w => w.Days).Single(d => d.DayIndex == index);

    [TestMethod]
    public async Task Weeks_PhaseNamedLikeItsWeek_ShowsTheHeadingOnce()
    {
        // 21 Day Fix style: phases called "Week 1", "Week 2", one week each. The fake localizer's week label is "CalendarWeekFormat(n)".
        static ProgramPhase Phase(string name) => new(name, [new ScheduleWeek([new ScheduleDay([new ScheduledSession("run")])])]);
        var program = TestCatalog.Program("p", 1, "run") with
        {
            // The third is the catalog's own English name, which a Czech week label ("T\u00fdden 3") would never equal.
            Tracks = [new ProgramTrack("t", "Track", [Phase("CalendarWeekFormat(1)"), Phase("calendarweekformat(2)"), Phase("Week 3"), Phase("Recovery")])],
        };
        var viewModel = CreateViewModel(new FakeCatalogService(program));
        await _repository.EnrollAsync("p", 1, "t", _today);

        await viewModel.LoadAsync();

        viewModel.Weeks.Select(w => w.IsPhaseStart).Should().Equal(false, false, false, true);
    }

    [TestMethod]
    public async Task CanFinish_EveryRequiredSessionCrossed_IsTrue()
    {
        var viewModel = await LoadAsync(_today.AddDays(-2), "run", "rest", "run+abs?");
        await _repository.CrossSessionAsync(_enrollmentId, 0, 0, _today.AddDays(-2));
        viewModel.CanFinish.Should().BeFalse();

        await _repository.CrossSessionAsync(_enrollmentId, 2, 0, _today);
        await viewModel.RefreshAsync();

        viewModel.CanFinish.Should().BeTrue();
    }

    [TestMethod]
    public async Task CanFinish_ReadOnlyButCompleteProgram_IsStillTrue()
    {
        var viewModel = await LoadAsync(_today, "run");
        await _repository.CrossSessionAsync(_enrollmentId, 0, 0, _today);
        var other = await _repository.EnrollAsync("p", 1, "t", _today);
        _service!.Invalidate();
        await _service.SetPrimaryAsync(other.Id);
        await _service.SelectAsync(_enrollmentId);
        _entitlements.IsPro = false;

        await viewModel.RefreshAsync();

        // Read-only stops crossing, not finishing: accountability is never paywalled.
        (viewModel.IsReadOnly, viewModel.CanFinish).Should().Be((true, true));
    }

    [TestMethod]
    public async Task Finish_EndsTheProgramAsFinished_AndOpensHistory()
    {
        var viewModel = await LoadAsync(_today, "run");
        await _repository.CrossSessionAsync(_enrollmentId, 0, 0, _today);
        await viewModel.RefreshAsync();

        await viewModel.FinishCommand.ExecuteAsync(null);

        var ended = (await _service!.GetHistoryAsync()).Should().ContainSingle().Subject.Enrollment;
        ended.EndReason.Should().Be(EnrollmentEndReason.Finished);
        _navigator.Sections.Should().Equal(NavigationSection.History);
    }

    [TestMethod]
    public async Task Finish_ProgramNotComplete_DoesNothing()
    {
        var viewModel = await LoadAsync(_today.AddDays(-1), "run", "run");
        await _repository.CrossSessionAsync(_enrollmentId, 0, 0, _today.AddDays(-1));
        await viewModel.RefreshAsync();

        await viewModel.FinishCommand.ExecuteAsync(null);

        (await _service!.GetAllAsync()).Should().ContainSingle();
        _navigator.Sections.Should().BeEmpty();
    }

    [TestMethod]
    public async Task CrossNext_StrictDayBeforeYesterday_ShakesAndDoesNotWrite()
    {
        var viewModel = await LoadStrictAsync(_today.AddDays(-2), "run", "run", "run");
        var old = Day(viewModel, 0);

        await viewModel.CrossNextCommand.ExecuteAsync(old);

        _repository.Crosses.Should().BeEmpty();
        old.ShakeRequested.Should().BeTrue();
        old.LockReason.Should().Be($"CalendarLockedStrictFormat({_today.AddDays(-1):d})", "a strict day closes at noon the day after");
        old.IsLocked.Should().BeTrue();
        Day(viewModel, 1).IsLocked.Should().BeFalse("yesterday stays open until noon");
    }

    [TestMethod]
    public async Task Load_StrictAtNoon_LocksYesterday()
    {
        var viewModel = await LoadStrictAsync(_today.AddDays(-1), "run", "run");

        _time.Advance(TimeSpan.FromHours(2) + TimeSpan.FromSeconds(2));

        Day(viewModel, 0).IsLocked.Should().BeTrue();
        Day(viewModel, 0).AutomationName.Should().Contain("CalendarDayLocked");
    }

    [TestMethod]
    public async Task CrossNext_LenientOldDay_Crosses()
    {
        var viewModel = await LoadAsync(_today.AddDays(-5), "run", "run", "run", "run", "run", "run");

        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));

        _repository.Crosses.Should().ContainSingle();
    }

    [TestMethod]
    public async Task ShiftSchedule_StrictWithAMissedDay_ExplainsWithoutAsking()
    {
        _prompts.ShiftDays = 2;
        var viewModel = await LoadStrictAsync(_today.AddDays(-2), "run", "run", "run");

        await viewModel.ShiftScheduleCommand.ExecuteAsync(null);

        _dialogs.Shown.Should().Equal("ShiftStrictTitle");
        _prompts.ShiftAsks.Should().Be(0);
        _repository.ShiftCalls.Should().BeEmpty();
    }

    [TestMethod]
    public async Task ChangeMode_ToStrict_AppliesFromToday()
    {
        _prompts.ModeAnswer = TrackingMode.Strict;
        var viewModel = await LoadAsync(_today.AddDays(-2), "run", "run", "run");

        await viewModel.ChangeModeCommand.ExecuteAsync(null);

        viewModel.Mode.Should().Be(TrackingMode.Strict);
        viewModel.ModeText.Should().Be("TrackingModeStrict");
        Day(viewModel, 0).IsLocked.Should().BeFalse("days before the switch keep lenient rules");
    }

    [TestMethod]
    public async Task ChangeMode_Cancelled_ChangesNothing()
    {
        var viewModel = await LoadAsync(_today, "run");

        await viewModel.ChangeModeCommand.ExecuteAsync(null);

        viewModel.Mode.Should().Be(TrackingMode.Lenient);
        (await _repository.GetActiveEnrollmentsAsync()).Single().ModeHistory.Should().BeNull();
    }

    [TestMethod]
    public async Task Streak_BackfilledDays_CountInBothModes()
    {
        var viewModel = await LoadAsync(_today.AddDays(-3), "run", "run", "run", "run");
        await _service!.CatchUpAsync(_enrollmentId, 3);
        await viewModel.RefreshAsync();

        viewModel.CurrentStreak.Should().Be(3);

        _prompts.ModeAnswer = TrackingMode.Strict;
        await viewModel.ChangeModeCommand.ExecuteAsync(null);

        viewModel.CurrentStreak.Should().Be(3);
    }

    [TestMethod]
    public async Task Streak_LenientMissedDay_IsGraced()
    {
        var viewModel = await LoadAsync(_today.AddDays(-2), "run", "run", "run");
        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));
        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 2));

        viewModel.CurrentStreak.Should().Be(2);
    }

    [TestMethod]
    public async Task CrossNext_StrictYesterdayDrawnPastNoon_SaysItsTooLate()
    {
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 21, 11, 59, 0, TimeSpan.Zero));
        _preferences.CrossOffStyle = CrossOffStyle.DrawYourself;
        _crossMoment.WhileDrawing = () => _time.Advance(TimeSpan.FromMinutes(2));
        var viewModel = await LoadStrictAsync(_today.AddDays(-1), "run", "run");

        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));

        _repository.Crosses.Should().BeEmpty();
        _dialogs.Shown.Should().Equal("CrossTooLateTitle");
    }

    [TestMethod]
    public async Task UncrossLast_StrictDayPastItsCutOff_WarnsItCantBeCrossedAgain()
    {
        var viewModel = await LoadStrictAsync(_today, "run", "run");
        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));
        _time.Advance(TimeSpan.FromDays(2));
        await viewModel.RefreshAsync();

        await viewModel.UncrossLastCommand.ExecuteAsync(Day(viewModel, 0));

        _confirmation.Messages.Should().ContainSingle().Which.Should().StartWith("UncrossFinalConfirmFormat");
    }

    [TestMethod]
    public async Task UncrossLast_LenientDay_UsesThePlainConfirmation()
    {
        var viewModel = await LoadAsync(_today.AddDays(-3), "run", "run", "run", "run");
        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));

        await viewModel.UncrossLastCommand.ExecuteAsync(Day(viewModel, 0));

        _confirmation.Messages.Should().ContainSingle().Which.Should().StartWith("UncrossConfirmFormat");
        _confirmation.Buttons.Should().Equal(("CalendarUncross", "UncrossKeep"));
    }

    [TestMethod]
    public async Task RefreshIfDateChanged_ResumedAfterNoon_LocksAStrictYesterday()
    {
        var viewModel = await LoadStrictAsync(_today.AddDays(-1), "run", "run");
        viewModel.Unload();
        _time.Advance(TimeSpan.FromHours(3));
        Day(viewModel, 0).IsLocked.Should().BeFalse("nothing refreshed while unloaded");

        await viewModel.RefreshIfDateChangedAsync();

        Day(viewModel, 0).IsLocked.Should().BeTrue();
    }

    [TestMethod]
    public async Task Strikes_Off_HidesTheCounter()
    {
        var viewModel = await LoadAsync(_today.AddDays(-3), "run", "run", "run", "run");

        viewModel.HasStrikes.Should().BeFalse();
        viewModel.StrikeCount.Should().Be(0);
        Day(viewModel, 1).IsStruck.Should().BeFalse();
    }

    [TestMethod]
    public async Task Strikes_TwoStrictMisses_CountMarkTheDaysAndWarn()
    {
        // 10:00: days 0 and 1 are closed, yesterday (day 2) is still open until noon.
        var viewModel = await LoadStrikesAsync(_today.AddDays(-3), TrackingMode.Strict, "run", "run", "run", "run", "run");

        viewModel.HasStrikes.Should().BeTrue();
        viewModel.StrikeCount.Should().Be(2);
        viewModel.StrikesText.Should().Be("StrikesCounterFormat(2)");
        viewModel.ShowStrikeWarning.Should().BeTrue();
        viewModel.StrikeWarningMessage.Should().Be("StrikesWarningStrict");
        Day(viewModel, 0).StrikeNumber.Should().Be(1);
        Day(viewModel, 1).StrikeNumber.Should().Be(2);
        Day(viewModel, 2).IsStruck.Should().BeFalse();
        Day(viewModel, 1).AutomationName.Should().Contain("CalendarDayStrikeFormat(2)");
    }

    [TestMethod]
    public async Task Strikes_ThirdClosesAtNoon_StrikesOutAndShowsTheMomentOnce()
    {
        var viewModel = await LoadStrikesAsync(_today.AddDays(-3), TrackingMode.Strict, "run", "run", "run", "run", "run");
        _time.Advance(TimeSpan.FromHours(2.5));

        await viewModel.RefreshAsync();
        await viewModel.RefreshAsync();

        (await _repository.GetAllEnrollmentsAsync()).Single().EndReason.Should().Be(EnrollmentEndReason.Failed);
        var moment = _crossMoment.Shown.Should().ContainSingle().Subject;
        moment.IsStruckOut.Should().BeTrue();
        moment.DayNumber.Should().Be(3);
        moment.StrokesAfter.Should().Be(0, "nothing is drawn");
        viewModel.ShowEmptyState.Should().BeTrue();
    }

    [TestMethod]
    public async Task StruckOut_StartAgain_StartsItAgainFromToday()
    {
        var viewModel = await LoadStrikesAsync(_today.AddDays(-3), TrackingMode.Strict, "run", "run", "run", "run", "run");
        _time.Advance(TimeSpan.FromHours(2.5));
        await viewModel.RefreshAsync();
        var failedId = _enrollmentId;

        await _crossMoment.Shown.Single().StartAgain!();

        var again = (await _repository.GetActiveEnrollmentsAsync()).Should().ContainSingle().Subject;
        again.Id.Should().Be(EnrollmentIds.RestartOf(failedId));
        again.StartDate.Should().Be(_today);
        again.Mode.Should().Be(TrackingMode.Strict);
        viewModel.HasEnrollment.Should().BeTrue();
        viewModel.StrikeCount.Should().Be(0);
        _crossMoment.Shown.Should().ContainSingle("the started-again program has nothing to show");
    }

    [TestMethod]
    public async Task StruckOut_WasSick_GoesOnWithoutTheStrikes()
    {
        var viewModel = await LoadStrikesAsync(_today.AddDays(-3), TrackingMode.Strict, "run", "run", "run", "run", "run");
        _prompts.BreakAnswer = new(_today.AddDays(-3), _today.AddDays(-1));
        _crossMoment.Excuses = 1;
        _time.Advance(TimeSpan.FromHours(2.5));

        await viewModel.RefreshAsync();

        (await _repository.GetActiveEnrollmentsAsync()).Should().ContainSingle().Which.Id.Should().Be(_enrollmentId);
        viewModel.HasEnrollment.Should().BeTrue();
        viewModel.StrikeCount.Should().Be(0);
        Day(viewModel, 0).IsToday.Should().BeTrue();
        _crossMoment.Shown.Should().ContainSingle();
        viewModel.ShiftNotice.Should().BeNullOrEmpty("undoing it would keep the program and lose its strikes");
    }

    [TestMethod]
    public async Task StruckOut_WasSickCancelled_ShowsTheMomentAgain()
    {
        var viewModel = await LoadStrikesAsync(_today.AddDays(-3), TrackingMode.Strict, "run", "run", "run", "run", "run");
        _prompts.BreakAnswer = null;
        _crossMoment.Excuses = 1;
        _time.Advance(TimeSpan.FromHours(2.5));

        await viewModel.RefreshAsync();

        _crossMoment.Shown.Should().HaveCount(2);
        (await _repository.GetAllEnrollmentsAsync()).Single().EndReason.Should().Be(EnrollmentEndReason.Failed);
    }

    [TestMethod]
    public async Task StruckOut_ReopenedWhileAskingAboutTheBreak_GoesBackToTheCalendar()
    {
        var viewModel = await LoadStrikesAsync(_today.AddDays(-3), TrackingMode.Strict, "run", "run", "run", "run", "run");
        _prompts.WhileAskingBreak = async () =>
        {
            await _repository.ReopenFailedAsync(_enrollmentId, []);
            _messenger.Send(new DataChangedMessage());
        };
        _crossMoment.Excuses = 1;
        _time.Advance(TimeSpan.FromHours(2.5));

        await viewModel.RefreshAsync();

        _crossMoment.Shown.Should().ContainSingle("it isn't struck out any more");
        viewModel.HasEnrollment.Should().BeTrue();
        _settings.Values.Should().NotContainKey(ActiveEnrollmentService.StruckOutShownPrefix + _enrollmentId.ToString("D"));
    }

    [TestMethod]
    public async Task UncrossLast_WouldStrike_SaysWhichStrike()
    {
        var viewModel = await LoadStrikesAsync(_today.AddDays(-3), TrackingMode.Strict, "run", "run", "run", "run", "run");
        await _repository.BackfillAsync(_enrollmentId, [new(0, 0, _today.AddDays(-3)), new(1, 0, _today.AddDays(-2))]);
        await viewModel.RefreshAsync();
        viewModel.StrikeCount.Should().Be(0);

        await viewModel.UncrossLastCommand.ExecuteAsync(Day(viewModel, 0));

        _confirmation.Messages.Should().ContainSingle().Which.Should().Be("UncrossStrikeConfirmFormat(1,Run,1)");
        viewModel.StrikeCount.Should().Be(1);
    }

    [TestMethod]
    public async Task Refresh_StrikeOutFails_StillShowsTheCalendar()
    {
        var viewModel = await LoadStrikesAsync(_today.AddDays(-1), TrackingMode.Strict, "run", "run", "run");
        _counting!.FailStrikeOut = true;
        await _service!.CrossAsync(_enrollmentId, 1, 0);

        var refresh = () => viewModel.RefreshAsync();

        await refresh.Should().NotThrowAsync();
        Day(viewModel, 1).IsComplete.Should().BeTrue();
    }

    [TestMethod]
    public async Task StruckOutMoment_MarkedOnlyOnceDismissed()
    {
        var viewModel = await LoadStrikesAsync(_today.AddDays(-3), TrackingMode.Strict, "run", "run", "run", "run", "run");
        _crossMoment.Hold = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _time.Advance(TimeSpan.FromHours(2.5));

        await viewModel.RefreshAsync();
        _settings.Values.Should().NotContainKey(ActiveEnrollmentService.StruckOutShownPrefix + _enrollmentId.ToString("D"), "still on screen");

        _crossMoment.Hold.SetResult();
        for (int i = 0; i < 500 && !_settings.Values.ContainsKey(ActiveEnrollmentService.StruckOutShownPrefix + _enrollmentId.ToString("D")); i++)
        {
            await Task.Delay(10);
        }

        _settings.Values[ActiveEnrollmentService.StruckOutShownPrefix + _enrollmentId.ToString("D")].Should().Be(ActiveEnrollmentService.StruckOutSeen);
    }

    [TestMethod]
    public async Task Strikes_ThirdHeldBackBySync_SaysItsPending()
    {
        // Signed in, last synced before the third strike's cut-off: it waits, and the page says so.
        _freshness = new() { LastPassStartedAt = new DateTimeOffset(_today.AddDays(-1).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero) };
        _time.Advance(TimeSpan.FromHours(2.5));
        var viewModel = await LoadStrikesAsync(_today.AddDays(-3), TrackingMode.Strict, "run", "run", "run", "run", "run");

        (await _repository.GetActiveEnrollmentsAsync()).Should().ContainSingle("not struck out before a sync confirms it");
        viewModel.StrikeCount.Should().Be(3);
        viewModel.StrikePending.Should().BeTrue();
        viewModel.StrikesText.Should().Be("StrikesPendingCounterFormat(3)");
        viewModel.ShowStrikeWarning.Should().BeFalse();
        _crossMoment.Shown.Should().BeEmpty();
    }

    [TestMethod]
    public async Task UncrossLast_DayStillOpen_IsNoStrike()
    {
        var viewModel = await LoadStrikesAsync(_today, TrackingMode.Strict, "run", "run");
        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 0));

        await viewModel.UncrossLastCommand.ExecuteAsync(Day(viewModel, 0));

        _confirmation.Messages.Should().ContainSingle().Which.Should().StartWith("UncrossConfirmFormat");
        viewModel.StrikeCount.Should().Be(0);
    }

    [TestMethod]
    public async Task Strikes_LenientDayCrossedLate_KeepsItsStrike()
    {
        // 13:00: day 0 graced, days 1 and 2 strikes; crossing day 2 now marks it done but keeps the strike.
        _time.Advance(TimeSpan.FromHours(3));
        var viewModel = await LoadStrikesAsync(_today.AddDays(-3), TrackingMode.Lenient, "run", "run", "run", "run", "run");

        await viewModel.CrossNextCommand.ExecuteAsync(Day(viewModel, 2));

        Day(viewModel, 2).IsComplete.Should().BeTrue();
        Day(viewModel, 2).StrikeNumber.Should().Be(2);
        viewModel.StrikeCount.Should().Be(2);
    }

    [TestMethod]
    public async Task UncrossLast_IntoTheThird_SaysItEndsAndStrikesOut()
    {
        var viewModel = await LoadStrikesAsync(_today.AddDays(-4), TrackingMode.Strict, [2], "run", "run", "run", "run", "run");
        viewModel.StrikeCount.Should().Be(2);

        await viewModel.UncrossLastCommand.ExecuteAsync(Day(viewModel, 2));

        _confirmation.Messages.Should().ContainSingle().Which.Should().StartWith("UncrossStrikeOutConfirmFormat");
        (await _repository.GetAllEnrollmentsAsync()).Single().EndReason.Should().Be(EnrollmentEndReason.Failed);
        _crossMoment.Shown.Should().ContainSingle().Which.IsStruckOut.Should().BeTrue();
    }

    [TestMethod]
    public async Task UncrossLast_Denied_DoesNotStrike()
    {
        var viewModel = await LoadStrikesAsync(_today.AddDays(-4), TrackingMode.Strict, [2], "run", "run", "run", "run", "run");
        _confirmation.Result = ConfirmationResult.Denied;

        await viewModel.UncrossLastCommand.ExecuteAsync(Day(viewModel, 2));

        (await _repository.GetActiveEnrollmentsAsync()).Should().ContainSingle();
        _crossMoment.Shown.Should().BeEmpty();
    }

    [TestMethod]
    public async Task ChangeMode_TurnStrikesOn_CountsFromToday()
    {
        _prompts.StrikesAnswer = true;
        var viewModel = await LoadAsync(_today.AddDays(-3), "run", "run", "run", "run");

        await viewModel.ChangeModeCommand.ExecuteAsync(null);

        _prompts.CanTurnOffStrikes.Should().BeTrue();
        viewModel.HasStrikes.Should().BeTrue();
        viewModel.StrikeCount.Should().Be(0, "misses before it was on don't count");
        (await _repository.GetActiveEnrollmentsAsync()).Single().StrikesSince.Should().Be(_today);
    }

    [TestMethod]
    public async Task ChangeMode_WithAStrike_CantTurnStrikesOff()
    {
        var viewModel = await LoadStrikesAsync(_today.AddDays(-2), TrackingMode.Strict, "run", "run", "run");

        await viewModel.ChangeModeCommand.ExecuteAsync(null);

        _prompts.CanTurnOffStrikes.Should().BeFalse();
    }

    [TestMethod]
    public async Task Strikes_LenientWarning_SaysToCrossByNoon()
    {
        // 13:00: day 0 uses the week's grace; days 1 and 2 are strikes (one week whichever day it starts on).
        _time.Advance(TimeSpan.FromHours(3));
        var viewModel = await LoadStrikesAsync(_today.AddDays(-3), TrackingMode.Lenient, "run", "run", "run", "run", "run");

        viewModel.StrikeCount.Should().Be(2);
        viewModel.StrikeWarningMessage.Should().Be("StrikesWarningLenient");
    }

    private Task<ProgramCalendarViewModel> LoadStrikesAsync(DateOnly start, TrackingMode mode, params string[] days) =>
        LoadStrikesAsync(start, mode, [], days);

    private async Task<ProgramCalendarViewModel> LoadStrikesAsync(DateOnly start, TrackingMode mode, int[] crossed, params string[] days)
    {
        var program = TestCatalog.Program("p", 1, days);
        var viewModel = CreateViewModel(new FakeCatalogService(program));
        var enrollment = await _repository.EnrollAsync("p", 1, "t", start);
        // Chosen on the start date: that mode and three strikes all along.
        enrollment.Mode = mode;
        enrollment.StrikesSince = start;
        _enrollmentId = enrollment.Id;
        // In time: backfilled crosses count as done on their day.
        await _repository.BackfillAsync(_enrollmentId, [.. crossed.Select(day => new BackfillSession(day, 0, start.AddDays(day)))]);

        await viewModel.LoadAsync();
        return viewModel;
    }

    private async Task<ProgramCalendarViewModel> LoadStrictAsync(DateOnly start, params string[] days)
    {
        var program = TestCatalog.Program("p", 1, days);
        var viewModel = CreateViewModel(new FakeCatalogService(program));
        var enrollment = await _repository.EnrollAsync("p", 1, "t", start);
        // Strict all along, as if it was chosen on the start date.
        enrollment.Mode = TrackingMode.Strict;
        _enrollmentId = enrollment.Id;
        await viewModel.LoadAsync();
        return viewModel;
    }

    [TestMethod]
    public async Task StopProgram_Asking_NamesTheProgramAndUsesVerbs()
    {
        var viewModel = await LoadAsync(_today, "run", "run");
        _confirmation.Result = ConfirmationResult.Denied;

        await viewModel.StopProgramCommand.ExecuteAsync(null);

        _confirmation.Destructive.Should().Equal(
            ("StopProgramTitleFormat(Program p r1)", "StopProgramMessage", "StopProgramConfirm", "StopProgramKeep"));
    }

    [TestMethod]
    public async Task StopProgram_KeepGoing_ChangesNothing()
    {
        var viewModel = await LoadAsync(_today, "run", "run");
        _confirmation.Result = ConfirmationResult.Denied;

        await viewModel.StopProgramCommand.ExecuteAsync(null);

        viewModel.HasEnrollment.Should().BeTrue();
        (await _service!.GetAllAsync()).Should().ContainSingle();
    }

    [TestMethod]
    public async Task StopProgram_Confirmed_EndsItAsAbandonedAndShowsTheEmptyState()
    {
        var viewModel = await LoadAsync(_today, "run", "run");

        await viewModel.StopProgramCommand.ExecuteAsync(null);

        (await _service!.GetHistoryAsync()).Should().ContainSingle()
            .Which.Enrollment.EndReason.Should().Be(EnrollmentEndReason.Abandoned);
        viewModel.ShowEmptyState.Should().BeTrue();
        viewModel.EnrollmentId.Should().BeNull();
    }

    [TestMethod]
    public async Task StopProgram_TwoPrograms_StopsTheShownOneThenShowsTheOther()
    {
        var (viewModel, first, second) = await LoadTwoAsync();
        await viewModel.SelectProgramAsync(viewModel.Programs.Single(p => p.Id == first));

        await viewModel.StopProgramCommand.ExecuteAsync(null);

        viewModel.EnrollmentId.Should().Be(second);
        viewModel.ShowProgramSwitcher.Should().BeFalse();

        await viewModel.StopProgramCommand.ExecuteAsync(null);

        viewModel.ShowEmptyState.Should().BeTrue();
    }

    [TestMethod]
    public async Task StopProgram_ReadOnly_IsAllowed()
    {
        var (viewModel, first, second) = await LoadTwoAsync();
        await _service!.SetPrimaryAsync(second);
        await viewModel.SelectProgramAsync(viewModel.Programs.Single(p => p.Id == first));
        _entitlements.SetPro(false);
        viewModel.IsReadOnly.Should().BeTrue();

        await viewModel.StopProgramCommand.ExecuteAsync(null);

        viewModel.EnrollmentId.Should().Be(second);
        viewModel.IsReadOnly.Should().BeFalse();
    }

    [TestMethod]
    public async Task StopProgram_Free_SaysHistoryShowsOnlyTheCurrentProgram()
    {
        _entitlements.IsPro = false;
        var viewModel = await LoadAsync(_today, "run");
        _confirmation.Result = ConfirmationResult.Denied;

        await viewModel.StopProgramCommand.ExecuteAsync(null);

        _confirmation.Destructive.Should().ContainSingle().Which.Text.Should().Be("StopProgramMessage StopProgramFreeHistory");
    }

    [TestMethod]
    public async Task StopProgram_SwitchedWhileAsking_StopsTheOneThatWasAskedAbout()
    {
        var (viewModel, first, second) = await LoadTwoAsync();
        await viewModel.SelectProgramAsync(viewModel.Programs.Single(p => p.Id == first));
        _confirmation.WhileAsking = () => viewModel.SelectProgramAsync(viewModel.Programs.Single(p => p.Id == second));

        await viewModel.StopProgramCommand.ExecuteAsync(null);

        (await _service!.GetAllAsync()).Select(e => e.Id).Should().Equal(second);
    }

    [TestMethod]
    public async Task StopProgram_EndedUnderThePage_DoesNotThrow()
    {
        var viewModel = await LoadAsync(_today, "run", "run");
        _counting!.FailWrites = true;

        var act = () => viewModel.StopProgramCommand.ExecuteAsync(null);

        await act.Should().NotThrowAsync();
    }

    private async Task<ProgramCalendarViewModel> LoadAsync(DateOnly start, params string[] days)
    {
        var program = TestCatalog.Program("p", 1, days);
        var viewModel = CreateViewModel(new FakeCatalogService(program));
        _enrollmentId = (await _repository.EnrollAsync("p", 1, "t", start)).Id;
        await viewModel.LoadAsync();
        return viewModel;
    }

    private ProgramCalendarViewModel CreateViewModel(FakeCatalogService catalog)
    {
        _service = TestEnrollments.Create(_repository, catalog, _messenger, _settings, _entitlements, _selection, freshness: _freshness);
        _counting = new(_service);
        return new(
            new FakeStringLocalizer(),
            _counting,
            catalog,
            _time,
            _messenger,
            new CrossingCoordinator(_preferences, _crossMoment, new FakeMarkingFeedback(), _counting, _journal, _journalDialogs, new ShowUp.Core.Tests.Achievements.FakeAchievementService(), Microsoft.Extensions.Logging.Abstractions.NullLogger<CrossingCoordinator>.Instance),
            _crossMoment,
            _confirmation,
            _dialogs,
            _prompts,
            _bonusDialog,
            _navigator,
            _journalDialogs,
            _journal,
            _preferences,
            _navigation,
            _entitlements,
            NullLogger<ProgramCalendarViewModel>.Instance);
    }

    /// <summary>Counts loads, and can fail writes the way an enrollment that ended under the page does.</summary>
    private sealed class CountingEnrollmentService(IActiveEnrollmentService inner) : IActiveEnrollmentService
    {
        public int Gets { get; set; }

        public bool FailWrites { get; set; }

        public Guid? SelectedEnrollmentId => inner.SelectedEnrollmentId;

        public void Invalidate() => inner.Invalidate();

        public Task<IReadOnlyList<ActiveEnrollment>> GetAllAsync() => inner.GetAllAsync();

        public Task<IReadOnlyList<ActiveEnrollment>> GetHistoryAsync() => inner.GetHistoryAsync();

        public Task<bool> FinishAsync(Guid enrollmentId) => inner.FinishAsync(enrollmentId);

        public Task<IReadOnlyList<CompletedSession>> GetHistoryCompletionsAsync(Guid enrollmentId) => inner.GetHistoryCompletionsAsync(enrollmentId);

        public Task<ActiveEnrollment?> GetSelectedAsync()
        {
            Gets++;
            return inner.GetSelectedAsync();
        }

        public Task<ActiveEnrollment?> GetAsync(Guid enrollmentId) => inner.GetAsync(enrollmentId);

        public Task SelectAsync(Guid enrollmentId) => inner.SelectAsync(enrollmentId);

        public Task<ActiveEnrollment?> GetPrimaryAsync() => inner.GetPrimaryAsync();

        public Task<bool> HasPrimaryChoiceAsync() => inner.HasPrimaryChoiceAsync();

        public Task SetPrimaryAsync(Guid enrollmentId) => inner.SetPrimaryAsync(enrollmentId);

        public bool IsReadOnly(ActiveEnrollment enrollment) => inner.IsReadOnly(enrollment);

        public Task<IReadOnlyList<CompletedSession>> GetCompletionsAsync(Guid enrollmentId) => inner.GetCompletionsAsync(enrollmentId);

        public Task<IReadOnlyList<BonusWorkoutEntity>> GetBonusWorkoutsAsync(Guid enrollmentId) => inner.GetBonusWorkoutsAsync(enrollmentId);

        public Task<ActiveEnrollment> EnrollAsync(
            WorkoutProgram program, ProgramTrack track, DateOnly startDate, TrackingMode mode = TrackingMode.Lenient, bool strikes = false) =>
            inner.EnrollAsync(program, track, startDate, mode, strikes);

        public Task<ActiveEnrollment> ReplaceAsync(
            Guid enrollmentId,
            EnrollmentEndReason reason,
            WorkoutProgram program,
            ProgramTrack track,
            DateOnly startDate,
            TrackingMode mode = TrackingMode.Lenient,
            bool strikes = false) =>
            inner.ReplaceAsync(enrollmentId, reason, program, track, startDate, mode, strikes);

        public Task SetStrikesAsync(Guid enrollmentId, bool on) => Write(() => inner.SetStrikesAsync(enrollmentId, on));

        public bool FailStrikeOut { get; set; }

        public Task<IReadOnlyList<Guid>> StrikeOutAsync() =>
            FailStrikeOut ? Task.FromException<IReadOnlyList<Guid>>(new InvalidOperationException("Database locked.")) : inner.StrikeOutAsync();

        public Task<int> StrikesAfterUncrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex) =>
            inner.StrikesAfterUncrossAsync(enrollmentId, dayIndex, sessionIndex);

        public Task<StruckOutProgram?> GetStruckOutAsync() => inner.GetStruckOutAsync();

        public Task MarkStruckOutShownAsync(Guid failedEnrollmentId, bool startedAgain) => inner.MarkStruckOutShownAsync(failedEnrollmentId, startedAgain);

        public Task<ActiveEnrollment> StartAgainAsync(Guid failedEnrollmentId) => inner.StartAgainAsync(failedEnrollmentId);

        public Task SetModeAsync(Guid enrollmentId, TrackingMode mode) => Write(() => inner.SetModeAsync(enrollmentId, mode));

        public Task EndAsync(Guid enrollmentId, EnrollmentEndReason reason) => Write(() => inner.EndAsync(enrollmentId, reason));

        public Task CrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex, string? inkJson = null, Guid? completionId = null) =>
            Write(() => inner.CrossAsync(enrollmentId, dayIndex, sessionIndex, inkJson, completionId));

        public Task UncrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex) => Write(() => inner.UncrossAsync(enrollmentId, dayIndex, sessionIndex));

        public Task ShiftAsync(Guid enrollmentId, DateOnly fromDate, int days) => Write(() => inner.ShiftAsync(enrollmentId, fromDate, days));

        public Task<BreakOffer?> GetBreakOfferAsync() => inner.GetBreakOfferAsync();

        public Task<BreakUndo> TakeBreakAsync(DateOnly from, DateOnly? until) => inner.TakeBreakAsync(from, until);

        public Task<BreakOffer?> GetStruckOutBreakOfferAsync(Guid failedEnrollmentId) => inner.GetStruckOutBreakOfferAsync(failedEnrollmentId);

        public Task KeepStruckOutAsync(Guid failedEnrollmentId, DateOnly from, DateOnly? until) => inner.KeepStruckOutAsync(failedEnrollmentId, from, until);

        public Task EndBreakAsync() => inner.EndBreakAsync();

        public Task UndoBreakAsync(BreakUndo undo) => inner.UndoBreakAsync(undo);

        public Task<bool> CanUndoBreakAsync(BreakUndo undo) => inner.CanUndoBreakAsync(undo);

        public Task RemoveLatestShiftAsync(Guid enrollmentId, ScheduleShift shift) => Write(() => inner.RemoveLatestShiftAsync(enrollmentId, shift));

        public Task RemoveFromHistoryAsync(Guid enrollmentId) => Write(() => inner.RemoveFromHistoryAsync(enrollmentId));

        public Task CatchUpAsync(Guid enrollmentId, int days) => Write(() => inner.CatchUpAsync(enrollmentId, days));

        public Task<Guid> AddFinishedAsync(WorkoutProgram program, ProgramTrack track, DateOnly startDate, DateOnly endDate) =>
            inner.AddFinishedAsync(program, track, startDate, endDate);

        public Task<IReadOnlyList<BonusWorkoutEntity>> GetBonusWorkoutsAsync(DateOnly from, DateOnly to) => inner.GetBonusWorkoutsAsync(from, to);

        public async Task<BonusWorkoutEntity> LogBonusAsync(string? workoutId, string title, DateOnly date, int? durationMinutes)
        {
            await Write(() => Task.CompletedTask);
            return await inner.LogBonusAsync(workoutId, title, date, durationMinutes);
        }

        public Task RemoveBonusAsync(Guid id) => inner.RemoveBonusAsync(id);

        private Task Write(Func<Task> write) =>
            FailWrites ? Task.FromException(new InvalidOperationException("Enrollment ended.")) : write();
    }

    private sealed class FakeDialogService : IDialogService
    {
        public List<string> Shown { get; } = [];

        public Task<ContentDialogResult> ShowAsync(string title, string content)
        {
            Shown.Add(title);
            return Task.FromResult(ContentDialogResult.Primary);
        }

        public Task<ContentDialogResult> ShowAsync(ContentDialog contentDialog) => Task.FromResult(ContentDialogResult.Primary);
    }

    private sealed class FakeCalendarPrompts : ICalendarPrompts
    {
        public int? ShiftDays { get; set; }

        public int ShiftAsks { get; private set; }

        public TrackingMode? ModeAnswer { get; set; }

        public bool? StrikesAnswer { get; set; }

        public bool? CanTurnOffStrikes { get; private set; }

        /// <summary>Answers with "Remove" instead of a number of days.</summary>
        public bool RemoveShift { get; set; }

        public (IReadOnlyList<ScheduleShift> Earlier, bool CanRemoveLatest) Offered { get; private set; } = ([], false);

        public Task<ShiftAnswer?> AskShiftAsync(IReadOnlyList<ScheduleShift> earlier, bool canRemoveLatest)
        {
            ShiftAsks++;
            Offered = (earlier, canRemoveLatest);
            return Task.FromResult<ShiftAnswer?>(RemoveShift ? new(RemoveLatest: true) : ShiftDays is { } days ? new(days) : null);
        }

        public BreakAnswer? BreakAnswer { get; set; }

        /// <summary>Runs while the break dialog is open, like a sync that arrives then.</summary>
        public Func<Task>? WhileAskingBreak { get; set; }

        public async Task<BreakAnswer?> AskBreakAsync(BreakOffer offer)
        {
            await (WhileAskingBreak?.Invoke() ?? Task.CompletedTask);
            return BreakAnswer;
        }

        public Task<TrackingChoice?> AskTrackingAsync(TrackingChoice current, bool canTurnOffStrikes)
        {
            CanTurnOffStrikes = canTurnOffStrikes;
            return Task.FromResult<TrackingChoice?>(ModeAnswer is null && StrikesAnswer is null
                ? null
                : new TrackingChoice(ModeAnswer ?? current.Mode, StrikesAnswer ?? current.Strikes));
        }
    }
}
