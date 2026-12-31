using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Catalog;
using ShowUp.Core.Storage;
using ShowUp.Core.Tests.Entitlements;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Tracking;

[TestClass]
public sealed class StrikeOutTests
{
    private static readonly DateOnly _today = new(2026, 11, 21);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeCatalogService _catalog = new(
        TestCatalog.Program("s", 1, "run", "run", "run", "run", "run", "run", "run", "run"),
        TestCatalog.Program("q", 1, "abs", "abs", "abs", "abs", "abs", "abs"));

    private readonly WeakReferenceMessenger _messenger = new();
    private readonly FakeSyncedSettings _settings = new();
    private readonly ShowUp.Core.Tests.ViewModels.FakeAppPreferences _preferences = new();
    private readonly FakeEntitlementService _entitlements = new() { IsPro = true };
    private readonly FakeTrackingRepository _repository;
    private readonly ActiveEnrollmentService _service;

    public StrikeOutTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _repository = new(_time);
        _service = TestEnrollments.Create(_repository, _catalog, _messenger, _settings, _entitlements, _preferences);
    }

    private async Task<ActiveEnrollment> StartAsync(string id = "s", TrackingMode mode = TrackingMode.Strict, bool strikes = true)
    {
        var program = (await _catalog.GetProgramAsync(id))!;
        return await _service.EnrollAsync(program, program.Tracks[0], _today, mode, strikes);
    }

    // Days 0..days-1 behind today, every one missed; 18:00, so a strict yesterday has closed.
    private void Advance(int days, int hour = 18) =>
        _time.SetUtcNow(new DateTimeOffset(_today.AddDays(days).ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero));

    private async Task<EnrollmentEntity> RowAsync(Guid id) => (await _repository.GetAllEnrollmentsAsync()).Single(e => e.Id == id);

    [TestMethod]
    public async Task Enroll_WithStrikes_CountsFromToday()
    {
        var active = await StartAsync();

        active.Enrollment.StrikesSince.Should().Be(_today);
    }

    [TestMethod]
    public async Task StrikeOut_ThirdStrictStrike_EndsTheProgramAsFailed()
    {
        var active = await StartAsync();
        Advance(3);

        var ended = await _service.StrikeOutAsync();

        ended.Should().Equal(active.Id);
        (await RowAsync(active.Id)).EndReason.Should().Be(EnrollmentEndReason.Failed);
        (await _service.GetAllAsync()).Should().BeEmpty();
    }

    [TestMethod]
    public async Task StrikeOut_StrictThirdDayBeforeNoon_KeepsRunning()
    {
        await StartAsync();
        Advance(3, hour: 11);

        (await _service.StrikeOutAsync()).Should().BeEmpty("yesterday can still be crossed until noon");
    }

    [TestMethod]
    public async Task StrikeOut_TwoStrikes_KeepsRunning()
    {
        await StartAsync();
        Advance(2);

        (await _service.StrikeOutAsync()).Should().BeEmpty();
    }

    [TestMethod]
    public async Task StrikeOut_CalledAgain_EndsItOnce()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();
        var endedAt = (await RowAsync(active.Id)).EndedAt;
        Advance(4);

        (await _service.StrikeOutAsync()).Should().BeEmpty();
        (await RowAsync(active.Id)).EndedAt.Should().Be(endedAt);
    }

    [TestMethod]
    public async Task StrikeOut_EndedOnAnotherDeviceMeanwhile_LeavesThatEnd()
    {
        var active = await StartAsync();
        await _service.GetAllAsync();
        Advance(3);

        // A sync brings in the other device's end before this one has re-read: its snapshot still says active.
        await _repository.EndEnrollmentAsync(active.Id, EnrollmentEndReason.Abandoned);

        (await _service.StrikeOutAsync()).Should().BeEmpty();
        (await RowAsync(active.Id)).EndReason.Should().Be(EnrollmentEndReason.Abandoned);
    }

    [TestMethod]
    public async Task StrikeOut_StrikesOff_NeverEnds()
    {
        await StartAsync(strikes: false);
        Advance(6);

        (await _service.StrikeOutAsync()).Should().BeEmpty();
    }

    [TestMethod]
    public async Task StrikeOut_LenientDaysCrossedLate_StillStrikeOut()
    {
        var active = await StartAsync(mode: TrackingMode.Lenient);
        Advance(6);

        // Six missed days over two weeks, two of them graced: four strikes. Crossing them late keeps every one.
        foreach (var day in new[] { 2, 3, 4, 5 })
        {
            await _service.CrossAsync(active.Id, day, 0);
        }

        (await _service.StrikeOutAsync()).Should().Equal(active.Id);
    }

    [TestMethod]
    public async Task StrikeOut_CaughtUpDays_NeverStrike()
    {
        var active = await StartAsync(mode: TrackingMode.Lenient);
        Advance(3);
        await _service.CatchUpAsync(active.Id, 3);

        (await _service.StrikeOutAsync()).Should().BeEmpty("a catch-up cross is done on its day");
        (await _service.StrikesAfterUncrossAsync(active.Id, 3, 0)).Should().Be(0);
    }

    [TestMethod]
    public async Task StrikeOut_AddedFinishedProgram_IsLeftFinished()
    {
        var program = (await _catalog.GetProgramAsync("s"))!;
        var id = await _service.AddFinishedAsync(program, program.Tracks[0], _today.AddDays(-20), _today.AddDays(-12));

        (await _service.StrikeOutAsync()).Should().BeEmpty();
        (await RowAsync(id)).EndReason.Should().Be(EnrollmentEndReason.Finished);
    }

    [TestMethod]
    public async Task StrikeOut_ReadOnlyProgram_IsLeftAlone()
    {
        var older = await StartAsync("q");
        var newer = await StartAsync();
        await _service.SetPrimaryAsync(newer.Id);
        _entitlements.IsPro = false;
        _service.Invalidate();
        Advance(3);

        var ended = await _service.StrikeOutAsync();

        ended.Should().Equal(newer.Id);
        (await RowAsync(older.Id)).EndedAt.Should().BeNull("a read-only program can't be crossed, so it can't strike out");
    }

    [TestMethod]
    public async Task ProLapsedAWeekThenRenewed_TheReadOnlyDaysNeverStrike()
    {
        var older = await StartAsync("q");
        var newer = await StartAsync();
        await _service.SetPrimaryAsync(newer.Id);
        await _service.CrossAsync(older.Id, 0, 0);
        await _service.CrossAsync(newer.Id, 0, 0);
        Advance(1, hour: 9);
        await _service.CrossAsync(older.Id, 1, 0);
        Lapse();

        await _service.StrikeOutAsync();
        (await RowAsync(older.Id)).StrikesPausedOn.Should().Be(_today.AddDays(1));

        // A week without crossing the read-only program, then Pro is back.
        Advance(7);
        (await _service.StrikeOutAsync()).Should().NotContain(older.Id);
        Renew();
        (await _service.StrikeOutAsync()).Should().BeEmpty();

        var row = await RowAsync(older.Id);
        row.EndedAt.Should().BeNull();
        row.StrikesPausedOn.Should().BeNull();
        row.StrikesSince.Should().Be(_today.AddDays(7));
        (await _service.StrikeOutAsync()).Should().BeEmpty("renewing doesn't strike out a second program for its read-only days");
    }

    [TestMethod]
    public async Task ProLapsed_StrikesFromBeforeTheLapseAreKept()
    {
        var older = await StartAsync("q");
        var newer = await StartAsync();
        await _service.SetPrimaryAsync(newer.Id);
        Advance(2);

        // Days 0 and 1 of the older program are strikes when it goes read-only.
        Lapse();
        await _service.StrikeOutAsync();
        (await RowAsync(older.Id)).StrikesCarried.Should().Be("0;1");

        Advance(4);
        Renew();
        await _service.StrikeOutAsync();
        (await RowAsync(older.Id)).EndedAt.Should().BeNull("two strikes carried, none since");

        // One more miss after the renewal is the third.
        Advance(5);
        (await _service.StrikeOutAsync()).Should().Contain(older.Id);
    }

    [TestMethod]
    public async Task RevivedAfterStartAgain_IsEndedAgainEvenReadOnly()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();
        var again = await _service.StartAgainAsync(active.Id);
        await _service.SetPrimaryAsync(again.Id);

        // A stale edit from another device made the struck-out row active again (last writer wins), and Pro lapsed.
        var row = await RowAsync(active.Id);
        row.EndedAt = null;
        row.EndReason = null;
        Lapse();

        await _service.StrikeOutAsync();

        (await RowAsync(active.Id)).EndReason.Should().Be(EnrollmentEndReason.Failed);
        (await _service.GetAllAsync()).Should().ContainSingle().Which.Id.Should().Be(again.Id);
    }

    [TestMethod]
    public async Task StrikeOut_SyncNotSinceTheThirdCutOff_Waits()
    {
        FakeSyncFreshness freshness = new() { LastPassStartedAt = new DateTimeOffset(_today.ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero) };
        var service = TestEnrollments.Create(_repository, _catalog, _messenger, _settings, _entitlements, _preferences, freshness: freshness);
        var program = (await _catalog.GetProgramAsync("s"))!;
        var active = await service.EnrollAsync(program, program.Tracks[0], _today, TrackingMode.Strict, strikes: true);
        Advance(3);

        (await service.StrikeOutAsync()).Should().BeEmpty("the last pass started before day 2 closed");

        // The third strike (day 2) closed at noon on day 3; a pass starting five minutes after it is enough.
        freshness.Synced(new DateTimeOffset(_today.AddDays(3).ToDateTime(new TimeOnly(12, 4)), TimeSpan.Zero));
        (await service.StrikeOutAsync()).Should().BeEmpty("a pass right at the cut-off may miss a cross pushed then");
        freshness.Synced(new DateTimeOffset(_today.AddDays(3).ToDateTime(new TimeOnly(12, 5)), TimeSpan.Zero));
        (await service.StrikeOutAsync()).Should().Equal(active.Id);
    }

    [TestMethod]
    public async Task StrikeOut_SignedOut_DecidesOnLocalData()
    {
        var service = TestEnrollments.Create(_repository, _catalog, _messenger, _settings, _entitlements, _preferences, freshness: new FakeSyncFreshness { Applies = false });
        var program = (await _catalog.GetProgramAsync("s"))!;
        var active = await service.EnrollAsync(program, program.Tracks[0], _today, TrackingMode.Strict, strikes: true);
        Advance(3);

        (await service.StrikeOutAsync()).Should().Equal(active.Id);
    }

    [TestMethod]
    public async Task Reopen_FewerThanThreeAfterAll_ReopensAndLetsTheMomentShowAgainLater()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();
        await _service.MarkStruckOutShownAsync(active.Id, startedAgain: false);

        // A cross made on time on another device arrives: day 1 was done after all. Judged once the end's day has closed here.
        _repository.AddCompletion(active.Id, new CompletedSession(1, 0, Guid.NewGuid(), _today.AddDays(1), CompletedAt: new(_today.AddDays(1).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero), OffsetMinutes: 0));
        Advance(4, hour: 12);
        await _service.StrikeOutAsync();

        (await RowAsync(active.Id)).EndedAt.Should().BeNull();
        _settings.Values[ActiveEnrollmentService.StruckOutShownPrefix + active.Id.ToString("D")].Should().Be(ActiveEnrollmentService.StruckOutReopened);
    }

    [TestMethod]
    public async Task Reopen_StartAgainTakenButNotSyncedYet_StaysEnded()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();
        await _settings.SetAsync(ActiveEnrollmentService.StruckOutShownPrefix + active.Id.ToString("D"), ActiveEnrollmentService.StruckOutStartedAgain);
        _repository.AddCompletion(active.Id, new CompletedSession(1, 0, Guid.NewGuid(), _today.AddDays(1), CompletedAt: new(_today.AddDays(1).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero), OffsetMinutes: 0));

        await _service.StrikeOutAsync();

        (await RowAsync(active.Id)).EndReason.Should().Be(EnrollmentEndReason.Failed);
    }

    [TestMethod]
    public async Task RemoveFromHistory_TheProgramStartedAfterAStrikeOut_DoesNotBringThatOneBack()
    {
        var failed = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();
        var program = (await _catalog.GetProgramAsync("q"))!;
        var next = await _service.EnrollAsync(program, program.Tracks[0], _today.AddDays(3));
        await _service.EndAsync(next.Id, EnrollmentEndReason.Abandoned);

        await _service.RemoveFromHistoryAsync(next.Id);
        _repository.AddCompletion(failed.Id, new CompletedSession(1, 0, Guid.NewGuid(), _today.AddDays(1), CompletedAt: new(_today.AddDays(1).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero), OffsetMinutes: 0));
        await _service.StrikeOutAsync();

        (await _service.GetStruckOutAsync()).Should().BeNull();
        (await RowAsync(failed.Id)).EndReason.Should().Be(EnrollmentEndReason.Failed);
    }

    [TestMethod]
    public async Task RemoveFromHistory_ARunningProgram_Throws()
    {
        var active = await StartAsync();

        var act = () => _service.RemoveFromHistoryAsync(active.Id);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task Reopen_CarriesTheStrikesAtTheEndAndCountsFromToday()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();
        _repository.AddCompletion(active.Id, new CompletedSession(1, 0, Guid.NewGuid(), _today.AddDays(1), CompletedAt: new(_today.AddDays(1).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero), OffsetMinutes: 0));

        // Days 3-5 close while it's (wrongly) ended; it can't be crossed then.
        Advance(6, hour: 13);
        await _service.StrikeOutAsync();

        var row = await RowAsync(active.Id);
        row.EndedAt.Should().BeNull();
        row.StrikesCarried.Should().Be("0;2", "days 0 and 2 were strikes at the end");
        row.StrikesSince.Should().Be(_today.AddDays(6));
        (await _service.StrikeOutAsync()).Should().BeEmpty("the days it spent ended never count");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Reopen_AProgramWasStartedAfterTheEnd_StaysStruckOut(bool pro)
    {
        _entitlements.IsPro = pro;
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();

        // The user moved on: another program, before the late cross arrived.
        await StartAsync("q", strikes: false);
        _repository.AddCompletion(active.Id, new CompletedSession(1, 0, Guid.NewGuid(), _today.AddDays(1), CompletedAt: new(_today.AddDays(1).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero), OffsetMinutes: 0));
        Advance(5);
        await _service.StrikeOutAsync();

        (await RowAsync(active.Id)).EndReason.Should().Be(EnrollmentEndReason.Failed);
    }

    [TestMethod]
    public async Task ReadOnly_NoPauseOnTheDayCountingStarted()
    {
        var older = await StartAsync("q");
        var newer = await StartAsync();
        await _service.SetPrimaryAsync(newer.Id);
        Lapse();

        await _service.StrikeOutAsync();
        (await RowAsync(older.Id)).StrikesPausedOn.Should().BeNull("at most one flip a day: it started counting today");

        Advance(1, hour: 9);
        await _service.StrikeOutAsync();
        (await RowAsync(older.Id)).StrikesPausedOn.Should().Be(_today.AddDays(1));
    }

    [TestMethod]
    public async Task ReadOnly_NoResumeOnThePauseDay()
    {
        var older = await StartAsync("q");
        var newer = await StartAsync();
        await _service.SetPrimaryAsync(newer.Id);
        Advance(1, hour: 9);
        Lapse();
        await _service.StrikeOutAsync();

        Renew();
        await _service.StrikeOutAsync();
        (await RowAsync(older.Id)).StrikesPausedOn.Should().Be(_today.AddDays(1), "paused today: the resume waits for tomorrow");

        Advance(2, hour: 9);
        await _service.StrikeOutAsync();
        (await RowAsync(older.Id)).StrikesPausedOn.Should().BeNull();
    }

    [TestMethod]
    public async Task StartAgain_Fails_LeavesNoMarker()
    {
        _entitlements.IsPro = false;
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();
        await StartAsync("q", strikes: false);

        var again = () => _service.StartAgainAsync(active.Id);

        await again.Should().ThrowAsync<InvalidOperationException>("Free with another program running");
        _settings.Values.Should().NotContainKey(ActiveEnrollmentService.StruckOutShownPrefix + active.Id.ToString("D"));
    }

    [TestMethod]
    public async Task Reopen_NoNewCrossOnAStrikeDay_NeverReopens()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();
        (await RowAsync(active.Id)).StrikesAtEnd.Should().Be("0;1;2");

        // Much later, with a cross on a day that wasn't a strike: no evidence against the strikes.
        _repository.AddCompletion(active.Id, new CompletedSession(5, 0, Guid.NewGuid(), _today.AddDays(5), CompletedAt: new(_today.AddDays(5).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero), OffsetMinutes: 0));
        Advance(9);
        await _service.StrikeOutAsync();

        (await RowAsync(active.Id)).EndReason.Should().Be(EnrollmentEndReason.Failed);
    }

    [TestMethod]
    public async Task Reopen_LateCrossOnAStrikeDay_IsNoEvidence()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();

        // Day 1 crossed, but after its cut-off: still a strike.
        _repository.AddCompletion(active.Id, new CompletedSession(1, 0, Guid.NewGuid(), _today.AddDays(2), CompletedAt: new(_today.AddDays(2).ToDateTime(new TimeOnly(15, 0)), TimeSpan.Zero), OffsetMinutes: 0));
        await _service.StrikeOutAsync();

        (await RowAsync(active.Id)).EndReason.Should().Be(EnrollmentEndReason.Failed);
    }

    [TestMethod]
    public async Task Reopen_AnAddedFinishedProgramIsNotMovingOn()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();

        // History tidying after the end: a program finished before the app (#102) is created ended, in the past.
        var program = (await _catalog.GetProgramAsync("q"))!;
        await _service.AddFinishedAsync(program, program.Tracks[0], _today.AddDays(-30), _today.AddDays(-25));
        _repository.AddCompletion(active.Id, new CompletedSession(1, 0, Guid.NewGuid(), _today.AddDays(1), CompletedAt: new(_today.AddDays(1).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero), OffsetMinutes: 0));
        await _service.StrikeOutAsync();

        (await RowAsync(active.Id)).EndedAt.Should().BeNull();
    }

    [TestMethod]
    public async Task Reopen_AProgramAddedAsFinishedEndingToday_IsNotMovingOn()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();

        // Added after the end, finishing today: created already ended, every cross backfilled.
        Advance(3, hour: 19);
        var program = (await _catalog.GetProgramAsync("q"))!;
        await _service.AddFinishedAsync(program, program.Tracks[0], _today.AddDays(-3), _today.AddDays(3));
        _repository.AddCompletion(active.Id, new CompletedSession(1, 0, Guid.NewGuid(), _today.AddDays(1), CompletedAt: new(_today.AddDays(1).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero), OffsetMinutes: 0));
        await _service.StrikeOutAsync();

        (await RowAsync(active.Id)).EndedAt.Should().BeNull();
    }

    [TestMethod]
    public async Task Reopen_AProgramStartedAfterTheEndThenStopped_IsMovingOn()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();
        var other = await StartAsync("q", strikes: false);
        await _service.EndAsync(other.Id, EnrollmentEndReason.Abandoned);

        _repository.AddCompletion(active.Id, new CompletedSession(1, 0, Guid.NewGuid(), _today.AddDays(1), CompletedAt: new(_today.AddDays(1).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero), OffsetMinutes: 0));
        await _service.StrikeOutAsync();

        (await RowAsync(active.Id)).EndReason.Should().Be(EnrollmentEndReason.Failed);
    }

    [TestMethod]
    public async Task SetStrikes_OffIsAPause_TheDaysOffNeverCount()
    {
        var active = await StartAsync();
        await _service.CrossAsync(active.Id, 0, 0);
        Advance(1, hour: 9);
        await _service.SetStrikesAsync(active.Id, on: false);

        // Five days off, none crossed; then back on.
        Advance(6, hour: 9);
        await _service.SetStrikesAsync(active.Id, on: true);

        var row = await RowAsync(active.Id);
        row.StrikesSince.Should().Be(_today.AddDays(6), "back on counts from that day");
        Advance(6, hour: 18);
        (await _service.StrikeOutAsync()).Should().BeEmpty("the days while it was off never count");
    }

    [TestMethod]
    public async Task SetStrikes_OffAndOn_DropsAStrictYesterdayBeforeNoon()
    {
        // Ruling: switching off and on again before noon lets an open yesterday go. Martin chose leniency.
        var active = await StartAsync();
        await _service.CrossAsync(active.Id, 0, 0);
        Advance(2, hour: 11);

        await _service.SetStrikesAsync(active.Id, on: false);
        await _service.SetStrikesAsync(active.Id, on: true);
        Advance(2, hour: 18);

        var off = () => _service.SetStrikesAsync(active.Id, on: false);
        await off.Should().NotThrowAsync("day 1 never became a strike, so it can still be switched off");
    }

    private void Lapse()
    {
        _entitlements.IsPro = false;
        _service.Invalidate();
    }

    private void Renew()
    {
        _entitlements.IsPro = true;
        _service.Invalidate();
    }

    [TestMethod]
    public async Task SetStrikes_OnLater_CountsOnlyFromThatDay()
    {
        var active = await StartAsync(strikes: false);
        Advance(3);
        await _service.SetStrikesAsync(active.Id, on: true);

        (await RowAsync(active.Id)).StrikesSince.Should().Be(_today.AddDays(3));
        (await _service.StrikeOutAsync()).Should().BeEmpty("the misses before it was on don't count");
    }

    [TestMethod]
    public async Task SetStrikes_OffWithAStrike_Throws()
    {
        var active = await StartAsync();
        Advance(2);

        var off = () => _service.SetStrikesAsync(active.Id, on: false);

        await off.Should().ThrowAsync<InvalidOperationException>();
        (await RowAsync(active.Id)).StrikesSince.Should().Be(_today);
    }

    [TestMethod]
    public async Task SetStrikes_OffWithNoStrike_TurnsItOff()
    {
        var active = await StartAsync();
        await _service.CrossAsync(active.Id, 0, 0);
        Advance(1);

        await _service.SetStrikesAsync(active.Id, on: false);

        (await RowAsync(active.Id)).HasStrikes.Should().BeFalse();
    }

    [TestMethod]
    public async Task GetStruckOut_StaysUntilDismissedThenIsMarkedForEveryDevice()
    {
        var active = await StartAsync();
        Advance(4);
        await _service.StrikeOutAsync();

        var struck = await _service.GetStruckOutAsync();

        struck!.Program.Id.Should().Be(active.Id);
        struck.Strikes.Final!.DayIndex.Should().Be(2);
        _settings.Values.Should().NotContainKey(ActiveEnrollmentService.StruckOutShownPrefix + active.Id.ToString("D"), "not shown until it's dismissed");
        (await _service.GetStruckOutAsync()).Should().NotBeNull();

        await _service.MarkStruckOutShownAsync(active.Id, startedAgain: false);

        _settings.Values[ActiveEnrollmentService.StruckOutShownPrefix + active.Id.ToString("D")].Should().Be(ActiveEnrollmentService.StruckOutSeen);
        (await _service.GetStruckOutAsync()).Should().BeNull();
    }

    [TestMethod]
    public async Task GetStruckOut_ShownOnAnotherDevice_IsNull()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();
        await _settings.SetAsync(ActiveEnrollmentService.StruckOutShownPrefix + active.Id.ToString("D"), ActiveEnrollmentService.StruckOutSeen);

        (await _service.GetStruckOutAsync()).Should().BeNull();
    }

    [TestMethod]
    public async Task MarkStruckOutShown_DismissedAfterStartAgain_KeepsStartAgain()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();

        await _service.MarkStruckOutShownAsync(active.Id, startedAgain: true);
        await _service.MarkStruckOutShownAsync(active.Id, startedAgain: false);

        _settings.Values[ActiveEnrollmentService.StruckOutShownPrefix + active.Id.ToString("D")].Should().Be(ActiveEnrollmentService.StruckOutStartedAgain);
    }

    [TestMethod]
    public async Task GetStruckOut_StartedAgainAlready_IsNull()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();
        await _service.StartAgainAsync(active.Id);

        (await _service.GetStruckOutAsync()).Should().BeNull();
    }

    [TestMethod]
    public async Task StartAgain_StartsTheSameProgramTodayWithStrikesAndMode()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();

        var again = await _service.StartAgainAsync(active.Id);

        again.Id.Should().Be(EnrollmentIds.RestartOf(active.Id));
        again.Program.Id.Should().Be("s");
        again.Track.Id.Should().Be("t");
        again.Enrollment.StartDate.Should().Be(_today.AddDays(3));
        again.Enrollment.Mode.Should().Be(TrackingMode.Strict);
        again.Enrollment.StrikesSince.Should().Be(_today.AddDays(3));
        _service.SelectedEnrollmentId.Should().Be(again.Id);
    }

    [TestMethod]
    public async Task StartAgain_Twice_KeepsOneEnrollment()
    {
        var active = await StartAsync();
        Advance(3);
        await _service.StrikeOutAsync();

        var first = await _service.StartAgainAsync(active.Id);
        var second = await _service.StartAgainAsync(active.Id);

        second.Id.Should().Be(first.Id);
        (await _service.GetAllAsync()).Should().ContainSingle();
    }

    [TestMethod]
    public async Task StartAgain_NotStruckOut_Throws()
    {
        var active = await StartAsync();

        var again = () => _service.StartAgainAsync(active.Id);

        await again.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task StartAgain_PrimaryStruckOut_NewOneIsPrimary()
    {
        var active = await StartAsync();
        await _service.SetPrimaryAsync(active.Id);
        Advance(3);
        await _service.StrikeOutAsync();

        var again = await _service.StartAgainAsync(active.Id);

        _settings.Values[ActiveEnrollmentService.PrimaryKey].Should().Be(again.Id.ToString("D"));
    }

    [TestMethod]
    public void RestartOf_IsStableAndDistinct()
    {
        Guid failed = Guid.Parse("6f1c1b7e-2d1e-4c5b-9b1a-3f6c0a7e9d10");

        EnrollmentIds.RestartOf(failed).Should().Be(EnrollmentIds.RestartOf(failed));
        EnrollmentIds.RestartOf(failed).Should().NotBe(failed);
        EnrollmentIds.RestartOf(failed).Should().NotBe(EnrollmentIds.RestartOf(EnrollmentIds.RestartOf(failed)));
        EnrollmentIds.RestartOf(failed).Version.Should().Be(8);
    }
}
