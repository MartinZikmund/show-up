using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Messages;
using ShowUp.Core.Storage;
using ShowUp.Core.Tests.Entitlements;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Tracking;

[TestClass]
public sealed class ActiveEnrollmentServiceTests
{
    private static readonly DateOnly _today = new(2026, 11, 21);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeCatalogService _catalog = new(
        TestCatalog.Program("p", 1, "run", "run", "run"),
        TestCatalog.Program("p", 2, "run", "run", "run", "run", "run"),
        TestCatalog.Program("q", 1, "abs", "abs"),
        TestCatalog.Program("o", 1, "run+abs?", "rest", "run", "run"));

    private readonly WeakReferenceMessenger _messenger = new();
    private readonly FakeSyncedSettings _settings = new();
    private readonly ShowUp.Core.Tests.ViewModels.FakeAppPreferences _preferences = new();
    private readonly FakeEntitlementService _entitlements = new() { IsPro = true };
    private readonly FakeTrackingRepository _repository;
    private readonly ActiveEnrollmentService _service;

    public ActiveEnrollmentServiceTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _repository = new(_time);
        _service = TestEnrollments.Create(_repository, _catalog, _messenger, _settings, _entitlements, _preferences);
    }

    [TestMethod]
    public async Task GetSelected_NoEnrollment_ReturnsNull()
    {
        var active = await _service.GetSelectedAsync();

        active.Should().BeNull();
    }

    [TestMethod]
    public async Task GetAll_RepositoryWrittenBehindItsBack_IsStaleUntilInvalidated()
    {
        (await _service.GetAllAsync()).Should().BeEmpty();
        await _repository.EnrollAsync("p", 1, "t", _today);

        (await _service.GetAllAsync()).Should().BeEmpty("the snapshot is cached");
        _service.Invalidate();

        (await _service.GetAllAsync()).Should().ContainSingle();
    }

    [TestMethod]
    public async Task DataChanged_DropsTheSnapshot()
    {
        await _service.GetAllAsync();
        await _repository.EnrollAsync("p", 1, "t", _today);

        _messenger.Send(new DataChangedMessage());

        (await _service.GetAllAsync()).Should().ContainSingle();
    }

    [TestMethod]
    public async Task GetSelected_PinnedRevision_ResolvesThatRevision()
    {
        await _repository.EnrollAsync("p", 1, "t", _today);

        var active = await _service.GetSelectedAsync();

        active!.Program.Revision.Should().Be(1);
        active.Calendar.DayCount.Should().Be(3);
    }

    [TestMethod]
    public async Task GetSelected_PinnedRevisionMissing_FallsBackToLatest()
    {
        await _repository.EnrollAsync("p", 7, "t", _today);

        var active = await _service.GetSelectedAsync();

        active!.Program.Revision.Should().Be(2);
        active.Calendar.DayCount.Should().Be(5);
    }

    [TestMethod]
    public async Task CrossAsync_ShiftedSchedule_UsesCalendarDate()
    {
        var enrollment = await _repository.EnrollAsync("p", 1, "t", _today.AddDays(-5));
        await _repository.ShiftScheduleAsync(enrollment.Id, _today.AddDays(-4), 2, 3);

        await _service.CrossAsync(enrollment.Id, 1, 0);

        _repository.Crosses.Should().ContainSingle().Which.Date.Should().Be(_today.AddDays(-2));
    }

    [TestMethod]
    public async Task CrossAsync_WithInk_PersistsInk()
    {
        var enrollment = await _repository.EnrollAsync("p", 1, "t", _today);

        await _service.CrossAsync(enrollment.Id, 0, 0, "[[0,0,1,1]]");

        _repository.Crosses.Should().ContainSingle().Which.Ink.Should().Be("[[0,0,1,1]]");
    }

    [TestMethod]
    public async Task ShiftAsync_ActiveEnrollment_PassesTrackDayCount()
    {
        var enrollment = await _repository.EnrollAsync("p", 2, "t", _today);

        await _service.ShiftAsync(enrollment.Id, _today, 3);

        _repository.ShiftCalls.Should().Equal((_today, 3, 5));
        (await _service.GetAsync(enrollment.Id))!.Calendar.DateOf(0).Should().Be(_today.AddDays(3));
    }

    [TestMethod]
    public async Task RemoveLatestShift_JustShifted_RestoresTheDates()
    {
        var active = await EnrollAsync("p");
        await _service.ShiftAsync(active.Id, _today, 3);

        await _service.RemoveLatestShiftAsync(active.Id, new ScheduleShift(_today, 3));

        (await _service.GetAsync(active.Id))!.Calendar.DateOf(0).Should().Be(_today);
    }

    [TestMethod]
    public async Task RemoveLatestShift_AMovedDayIsCrossed_Throws()
    {
        var active = await EnrollAsync("p");
        await _service.ShiftAsync(active.Id, _today, 1);
        _time.Advance(TimeSpan.FromDays(1));
        await _service.CrossAsync(active.Id, 0, 0);

        Func<Task> act = () => _service.RemoveLatestShiftAsync(active.Id, new ScheduleShift(_today, 1));

        await act.Should().ThrowAsync<InvalidOperationException>();
        (await _service.GetAsync(active.Id))!.Calendar.Shifts.Should().ContainSingle();
    }

    [TestMethod]
    public async Task CrossAsync_Crossed_SendsMessage()
    {
        var enrollment = await _repository.EnrollAsync("p", 1, "t", _today);
        var messages = 0;
        _messenger.Register<TrackingChangedMessage>(this, (_, _) => messages++);

        await _service.CrossAsync(enrollment.Id, 0, 0);

        messages.Should().Be(1);
    }

    [TestMethod]
    public async Task ReplaceAsync_Succeeds_SwitchesTheActiveEnrollment()
    {
        var old = await _repository.EnrollAsync("p", 1, "t", _today);
        var program = (await _catalog.GetProgramAsync("p", 2))!;

        var replaced = await _service.ReplaceAsync(old.Id, EnrollmentEndReason.Abandoned, program, program.Tracks[0], _today);

        replaced.Program.Revision.Should().Be(2);
        (await _service.GetAllAsync()).Select(e => e.Id).Should().Equal(replaced.Id);
        (await _service.GetSelectedAsync())!.Id.Should().Be(replaced.Id);
    }

    [TestMethod]
    public async Task ReplaceAsync_EnrollFails_OldEnrollmentStaysActive()
    {
        var old = await _repository.EnrollAsync("p", 1, "t", _today);
        var program = (await _catalog.GetProgramAsync("p", 2))!;
        _repository.FailEnroll = true;

        Func<Task> act = () => _service.ReplaceAsync(old.Id, EnrollmentEndReason.Abandoned, program, program.Tracks[0], _today);

        await act.Should().ThrowAsync<InvalidOperationException>();
        (await _service.GetSelectedAsync())!.Id.Should().Be(old.Id);
    }

    [TestMethod]
    public async Task ReplaceAsync_ReplacingThePrimary_NewOneBecomesPrimary()
    {
        var old = await _repository.EnrollAsync("p", 1, "t", _today);
        await _service.SetPrimaryAsync(old.Id);
        var program = (await _catalog.GetProgramAsync("q"))!;

        var replaced = await _service.ReplaceAsync(old.Id, EnrollmentEndReason.Abandoned, program, program.Tracks[0], _today);

        _settings.Values[ActiveEnrollmentService.PrimaryKey].Should().Be(replaced.Id.ToString("D"));
    }

    [TestMethod]
    public async Task EndAsync_ActiveEnrollment_LeavesNoActiveEnrollment()
    {
        var enrollment = await _repository.EnrollAsync("p", 1, "t", _today);

        await _service.EndAsync(enrollment.Id, EnrollmentEndReason.Abandoned);

        (await _service.GetSelectedAsync()).Should().BeNull();
    }

    [TestMethod]
    public async Task EndAsync_ActiveEnrollment_KeepsItsCrossesAndAnnouncesTheChangeOnce()
    {
        var active = await EnrollAsync("p");
        await _service.CrossAsync(active.Id, 0, 0);
        var messages = 0;
        _messenger.Register<TrackingChangedMessage>(this, (_, _) => messages++);

        await _service.EndAsync(active.Id, EnrollmentEndReason.Abandoned);

        messages.Should().Be(1);
        var ended = (await _service.GetHistoryAsync()).Should().ContainSingle().Subject.Enrollment;
        ended.EndReason.Should().Be(EnrollmentEndReason.Abandoned);
        ended.EndedAt.Should().Be(_time.GetUtcNow());
        (await _service.GetHistoryCompletionsAsync(active.Id)).Should().ContainSingle();
    }

    [TestMethod]
    public async Task EndAsync_ReadOnlyEnrollment_EndsItAndKeepsThePrimary()
    {
        var a = await EnrollAsync("p");
        var b = await EnrollAsync("q");
        await _service.SetPrimaryAsync(a.Id);
        _entitlements.SetPro(false);

        await _service.EndAsync(b.Id, EnrollmentEndReason.Abandoned);

        (await _service.GetAllAsync()).Select(e => e.Id).Should().Equal(a.Id);
        (await _service.GetPrimaryAsync())!.Id.Should().Be(a.Id);
    }

    [TestMethod]
    public async Task EndAsync_PrimaryWhileLapsed_TheNewestOfTheRestBecomesWritable()
    {
        var a = await EnrollAsync("p");
        _time.Advance(TimeSpan.FromMinutes(1));
        var b = await EnrollAsync("q");
        _time.Advance(TimeSpan.FromMinutes(1));
        var c = await EnrollAsync("o");
        await _service.SetPrimaryAsync(a.Id);
        _entitlements.SetPro(false);

        await _service.EndAsync(a.Id, EnrollmentEndReason.Abandoned);

        _service.IsReadOnly((await _service.GetAsync(c.Id))!).Should().BeFalse();
        _service.IsReadOnly((await _service.GetAsync(b.Id))!).Should().BeTrue();
    }

    [TestMethod]
    public async Task GetBonusWorkoutsAsync_BonusOutsideCalendar_IsExcluded()
    {
        var enrollment = await _repository.EnrollAsync("p", 1, "t", _today);
        await _service.LogBonusAsync(null, "Inside", _today, null);
        await _repository.LogBonusAsync(null, "Outside", _today.AddDays(-10), null);

        var bonuses = await _service.GetBonusWorkoutsAsync(enrollment.Id);

        bonuses.Select(b => b.Title).Should().Equal("Inside");
    }

    [TestMethod]
    public async Task Enroll_ProWithActive_StartsAlongsideAndSelectsIt()
    {
        var first = await EnrollAsync("p");

        var second = await EnrollAsync("q");

        (await _service.GetAllAsync()).Select(e => e.Id).Should().BeEquivalentTo([first.Id, second.Id]);
        (await _service.GetSelectedAsync())!.Id.Should().Be(second.Id);
    }

    [TestMethod]
    public async Task Enroll_FreeWithActive_Throws()
    {
        _entitlements.IsPro = false;
        await EnrollAsync("p");

        Func<Task> act = () => EnrollAsync("q");

        await act.Should().ThrowAsync<InvalidOperationException>();
        (await _service.GetAllAsync()).Should().ContainSingle();
    }

    [TestMethod]
    public async Task Cross_OnEnrollmentB_DoesNotTouchA()
    {
        var a = await EnrollAsync("p");
        var b = await EnrollAsync("q");

        await _service.CrossAsync(b.Id, 0, 0);

        (await _service.GetCompletionsAsync(b.Id)).Should().ContainSingle();
        (await _service.GetCompletionsAsync(a.Id)).Should().BeEmpty();
        _repository.CrossesByEnrollment.Should().Equal((b.Id, 0, 0));
    }

    [TestMethod]
    public async Task Select_PersistsPerDevice_SurvivesANewServiceButIsNotSynced()
    {
        var a = await EnrollAsync("p");
        await EnrollAsync("q");

        await _service.SelectAsync(a.Id);
        var reloaded = TestEnrollments.Create(_repository, _catalog, _messenger, _settings, _entitlements, _preferences);

        _preferences.SelectedEnrollmentId.Should().Be(a.Id);
        _settings.Values.Keys.Should().NotContain(k => k.Contains("selected"));

        (await reloaded.GetSelectedAsync())!.Id.Should().Be(a.Id);
        reloaded.SelectedEnrollmentId.Should().Be(a.Id);
    }

    [TestMethod]
    public async Task Select_EndedEnrollment_FallsBackToNewest()
    {
        var a = await EnrollAsync("p");
        var b = await EnrollAsync("q");
        await _service.SelectAsync(a.Id);

        await _service.EndAsync(a.Id, EnrollmentEndReason.Abandoned);

        (await _service.GetSelectedAsync())!.Id.Should().Be(b.Id);
    }

    [TestMethod]
    public async Task Lapse_TwoActive_OnlyPrimaryCrossable()
    {
        var a = await EnrollAsync("p");
        var b = await EnrollAsync("q");
        await _service.SetPrimaryAsync(a.Id);
        _entitlements.SetPro(false);

        await _service.CrossAsync(a.Id, 0, 0);
        Func<Task> crossB = () => _service.CrossAsync(b.Id, 0, 0);

        await crossB.Should().ThrowAsync<EnrollmentReadOnlyException>();
        _service.IsReadOnly((await _service.GetAsync(a.Id))!).Should().BeFalse();
        _service.IsReadOnly((await _service.GetAsync(b.Id))!).Should().BeTrue();
        _repository.CrossesByEnrollment.Should().Equal((a.Id, 0, 0));
    }

    [TestMethod]
    public async Task Lapse_NoPrimaryChosen_MostRecentlyStartedStaysWritable()
    {
        var a = await EnrollAsync("p");
        _time.Advance(TimeSpan.FromMinutes(1));
        var b = await EnrollAsync("q");
        _entitlements.SetPro(false);

        (await _service.GetPrimaryAsync())!.Id.Should().Be(b.Id);
        (await _service.HasPrimaryChoiceAsync()).Should().BeFalse();
        _service.IsReadOnly((await _service.GetAsync(a.Id))!).Should().BeTrue();
    }

    [TestMethod]
    public async Task Lapse_ProComesBack_NothingIsReadOnly()
    {
        var a = await EnrollAsync("p");
        await EnrollAsync("q");
        await _service.SetPrimaryAsync(a.Id);
        _entitlements.SetPro(false);

        _entitlements.SetPro(true);

        (await _service.GetAllAsync()).Should().OnlyContain(e => !_service.IsReadOnly(e));
    }

    [TestMethod]
    public async Task EntitlementChanged_SendsTrackingMessage()
    {
        var messages = 0;
        _messenger.Register<TrackingChangedMessage>(this, (_, _) => messages++);

        _entitlements.SetPro(false);

        messages.Should().Be(1);
    }

    [TestMethod]
    public async Task Replace_ReadOnlyEnrollment_Throws()
    {
        var a = await EnrollAsync("p");
        var b = await EnrollAsync("q");
        await _service.SetPrimaryAsync(a.Id);
        _entitlements.SetPro(false);
        var program = (await _catalog.GetProgramAsync("q"))!;

        Func<Task> act = () => _service.ReplaceAsync(b.Id, EnrollmentEndReason.Abandoned, program, program.Tracks[0], _today);

        await act.Should().ThrowAsync<EnrollmentReadOnlyException>();
        (await _service.GetAllAsync()).Select(e => e.Id).Should().Contain(b.Id);
    }

    [TestMethod]
    public async Task Finish_AllRequiredCrossed_EndsAsFinished()
    {
        var active = await EnrollAsync("q", daysAgo: 1);
        await _service.CrossAsync(active.Id, 0, 0);
        await _service.CrossAsync(active.Id, 1, 0);

        var finished = await _service.FinishAsync(active.Id);

        finished.Should().BeTrue();
        (await _service.GetAllAsync()).Should().BeEmpty();
        var ended = (await _service.GetHistoryAsync()).Should().ContainSingle().Subject.Enrollment;
        ended.EndReason.Should().Be(EnrollmentEndReason.Finished);
        ended.EndedAt.Should().NotBeNull();
    }

    [TestMethod]
    public async Task Finish_DayMissing_ReturnsFalseAndStaysActive()
    {
        var active = await EnrollAsync("q", daysAgo: 1);
        await _service.CrossAsync(active.Id, 1, 0);

        var finished = await _service.FinishAsync(active.Id);

        finished.Should().BeFalse();
        (await _service.GetAllAsync()).Should().ContainSingle().Which.Id.Should().Be(active.Id);
    }

    [TestMethod]
    public async Task Finish_ReadOnlyButCompleteEnrollment_Finishes()
    {
        var a = await EnrollAsync("p");
        var b = await EnrollAsync("q", daysAgo: 1);
        await _service.CrossAsync(b.Id, 0, 0);
        await _service.CrossAsync(b.Id, 1, 0);
        await _service.SetPrimaryAsync(a.Id);
        _entitlements.SetPro(false);

        // Like stopping it, finishing is allowed after a lapse: it records what was done, it changes no tracking.
        (await _service.FinishAsync(b.Id)).Should().BeTrue();

        (await _service.GetHistoryAsync()).Single(e => e.Id == b.Id).Enrollment.EndReason.Should().Be(EnrollmentEndReason.Finished);
    }

    [TestMethod]
    public async Task Finish_SendsOneTrackingChangedMessage()
    {
        var active = await EnrollAsync("q", daysAgo: 1);
        await _service.CrossAsync(active.Id, 0, 0);
        await _service.CrossAsync(active.Id, 1, 0);
        var messages = 0;
        _messenger.Register<TrackingChangedMessage>(this, (_, _) => messages++);

        await _service.FinishAsync(active.Id);

        messages.Should().Be(1);
    }

    [TestMethod]
    public async Task CatchUp_FirstDays_CrossesRequiredSessionsOnTheirDates()
    {
        var active = await EnrollAsync("o", daysAgo: 3);

        await _service.CatchUpAsync(active.Id, 3);

        _repository.Backfills.Should().ContainSingle().Which.Sessions.Should().Equal(
            new BackfillSession(0, 0, _today.AddDays(-3)),
            new BackfillSession(1, 0, _today.AddDays(-2)),
            new BackfillSession(2, 0, _today.AddDays(-1)));
        _repository.Crosses.Should().BeEmpty("a backfill is not a live cross");
    }

    [TestMethod]
    public async Task CatchUp_ShiftedSchedule_UsesTheShiftedDates()
    {
        var active = await EnrollAsync("o", daysAgo: 5);
        await _service.ShiftAsync(active.Id, _today.AddDays(-4), 2);

        await _service.CatchUpAsync(active.Id, 3);

        _repository.Backfills.Single().Sessions.Select(s => s.Date)
            .Should().Equal(_today.AddDays(-5), _today.AddDays(-2), _today.AddDays(-1));
    }

    [TestMethod]
    public async Task CatchUp_ReadOnlyEnrollment_Throws()
    {
        var a = await EnrollAsync("p", daysAgo: 2);
        var b = await EnrollAsync("o", daysAgo: 2);
        await _service.SetPrimaryAsync(a.Id);
        _entitlements.SetPro(false);

        Func<Task> act = () => _service.CatchUpAsync(b.Id, 2);

        await act.Should().ThrowAsync<EnrollmentReadOnlyException>();
        _repository.Backfills.Should().BeEmpty();
    }

    [TestMethod]
    public async Task CatchUp_MoreDaysThanTheTrack_StopsAtItsEnd()
    {
        var active = await EnrollAsync("q", daysAgo: 5);

        await _service.CatchUpAsync(active.Id, 5);

        _repository.Backfills.Single().Sessions.Select(s => s.DayIndex).Should().Equal(0, 1);
    }

    [TestMethod]
    public async Task CatchUp_NoDays_WritesNothing()
    {
        var active = await EnrollAsync("o", daysAgo: 3);

        await _service.CatchUpAsync(active.Id, 0);

        _repository.Backfills.Should().BeEmpty();
    }

    [TestMethod]
    public async Task CatchUp_SendsOneTrackingChangedMessage()
    {
        var active = await EnrollAsync("o", daysAgo: 3);
        var messages = 0;
        _messenger.Register<TrackingChangedMessage>(this, (_, _) => messages++);

        await _service.CatchUpAsync(active.Id, 2);

        messages.Should().Be(1);
    }

    [TestMethod]
    public async Task AddFinished_SpanShorterThanTheTrack_ClampsDatesToTheEnd()
    {
        var program = (await _catalog.GetProgramAsync("o"))!;
        var start = _today.AddDays(-10);

        await _service.AddFinishedAsync(program, program.Tracks[0], start, start.AddDays(2));

        _repository.Backfills.Single().Sessions.Should().Equal(
            new BackfillSession(0, 0, start),
            new BackfillSession(1, 0, start.AddDays(1)),
            new BackfillSession(2, 0, start.AddDays(2)),
            new BackfillSession(3, 0, start.AddDays(2)));
    }

    [TestMethod]
    public async Task AddFinished_FreeWithARunningProgram_LeavesItRunningAndSelected()
    {
        _entitlements.IsPro = false;
        var running = await EnrollAsync("p");
        var program = (await _catalog.GetProgramAsync("q"))!;

        var added = await _service.AddFinishedAsync(program, program.Tracks[0], _today.AddDays(-30), _today.AddDays(-29));

        (await _service.GetAllAsync()).Should().ContainSingle().Which.Id.Should().Be(running.Id);
        (await _service.GetSelectedAsync())!.Id.Should().Be(running.Id);
        var history = await _service.GetHistoryAsync();
        history.Select(e => e.Id).Should().Equal(running.Id, added);
        history[1].Enrollment.EndReason.Should().Be(EnrollmentEndReason.Finished);
    }

    [TestMethod]
    public async Task AddFinished_SendsOneTrackingChangedMessage()
    {
        var program = (await _catalog.GetProgramAsync("q"))!;
        var messages = 0;
        _messenger.Register<TrackingChangedMessage>(this, (_, _) => messages++);

        await _service.AddFinishedAsync(program, program.Tracks[0], _today.AddDays(-3), _today.AddDays(-2));

        messages.Should().Be(1);
    }

    [TestMethod]
    public async Task AddFinished_EndBeforeStart_Throws()
    {
        var program = (await _catalog.GetProgramAsync("q"))!;

        Func<Task> act = () => _service.AddFinishedAsync(program, program.Tracks[0], _today, _today.AddDays(-1));

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
        _repository.Backfills.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Enroll_StrictStartingInThePast_DaysBeforeTodayStayLenient()
    {
        var active = await EnrollAsync("p", daysAgo: 2, TrackingMode.Strict);

        var modes = ModeTimeline.Of(active.Enrollment);
        modes.Current.Should().Be(TrackingMode.Strict);
        modes.On(_today.AddDays(-1)).Should().Be(TrackingMode.Lenient);
        modes.On(_today).Should().Be(TrackingMode.Strict);
    }

    [TestMethod]
    [DataRow(1, 11, true)]
    [DataRow(1, 12, false)]
    [DataRow(2, 9, false)]
    public async Task Cross_StrictPastDay_OnlyYesterdayBeforeNoon(int daysLater, int hour, bool crosses)
    {
        var active = await EnrollAsync("p", mode: TrackingMode.Strict);
        _time.SetUtcNow(new DateTimeOffset(_today.AddDays(daysLater).ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero));

        Func<Task> act = () => _service.CrossAsync(active.Id, 0, 0);

        if (crosses)
        {
            await act.Should().NotThrowAsync();
            _repository.Crosses.Should().ContainSingle();
        }
        else
        {
            await act.Should().ThrowAsync<InvalidOperationException>();
            _repository.Crosses.Should().BeEmpty();
        }
    }

    [TestMethod]
    public async Task Cross_LenientOldDay_Crosses()
    {
        var active = await EnrollAsync("p");
        _time.Advance(TimeSpan.FromDays(2));

        await _service.CrossAsync(active.Id, 0, 0);

        _repository.Crosses.Should().ContainSingle();
    }

    [TestMethod]
    public async Task Shift_StrictWithAMissedDayBehindToday_ThrowsAndWritesNothing()
    {
        var active = await EnrollAsync("p", mode: TrackingMode.Strict);
        _time.Advance(TimeSpan.FromDays(1) + TimeSpan.FromHours(3));

        Func<Task> act = () => _service.ShiftAsync(active.Id, _today.AddDays(1), 1);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _repository.ShiftCalls.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Shift_StrictMissThenSwitchedToLenient_Shifts()
    {
        var active = await EnrollAsync("p", mode: TrackingMode.Strict);
        _time.Advance(TimeSpan.FromDays(2));
        Func<Task> blocked = () => _service.ShiftAsync(active.Id, _today.AddDays(2), 1);
        await blocked.Should().ThrowAsync<InvalidOperationException>();

        await _service.SetModeAsync(active.Id, TrackingMode.Lenient);
        await _service.ShiftAsync(active.Id, _today.AddDays(2), 1);

        _repository.ShiftCalls.Should().ContainSingle();
    }

    [TestMethod]
    public async Task Shift_StrictWithNothingMissed_Shifts()
    {
        var active = await EnrollAsync("p", mode: TrackingMode.Strict);
        await _service.CrossAsync(active.Id, 0, 0);
        _time.Advance(TimeSpan.FromDays(1));

        await _service.ShiftAsync(active.Id, _today.AddDays(1), 1);

        _repository.ShiftCalls.Should().ContainSingle();
    }

    [TestMethod]
    public async Task CatchUp_Strict_ThrowsAndWritesNothing()
    {
        var active = await EnrollAsync("o", daysAgo: 3, TrackingMode.Strict);

        Func<Task> act = () => _service.CatchUpAsync(active.Id, 3);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _repository.Backfills.Should().BeEmpty();
    }

    [TestMethod]
    public async Task SetMode_SwitchesFromTodayAndNotifies()
    {
        var active = await EnrollAsync("p", daysAgo: 2);
        var messages = 0;
        _messenger.Register<TrackingChangedMessage>(this, (_, _) => messages++);

        await _service.SetModeAsync(active.Id, TrackingMode.Strict);

        var modes = ModeTimeline.Of((await _service.GetAsync(active.Id))!.Enrollment);
        modes.Current.Should().Be(TrackingMode.Strict);
        modes.On(_today.AddDays(-1)).Should().Be(TrackingMode.Lenient, "past days keep the mode they had");
        messages.Should().Be(1);
    }

    [TestMethod]
    public async Task SetMode_ReadOnlyEnrollment_Throws()
    {
        var a = await EnrollAsync("p");
        var b = await EnrollAsync("o");
        await _service.SetPrimaryAsync(a.Id);
        _entitlements.SetPro(false);

        Func<Task> act = () => _service.SetModeAsync(b.Id, TrackingMode.Strict);

        await act.Should().ThrowAsync<EnrollmentReadOnlyException>();
    }

    private async Task<ActiveEnrollment> EnrollAsync(string programId, int daysAgo = 0, TrackingMode mode = TrackingMode.Lenient)
    {
        var program = (await _catalog.GetProgramAsync(programId))!;
        return await _service.EnrollAsync(program, program.Tracks[0], _today.AddDays(-daysAgo), mode);
    }
}
