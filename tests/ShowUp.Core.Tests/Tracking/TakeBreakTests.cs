using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Reminders;
using ShowUp.Core.Storage;
using ShowUp.Core.Tests.Entitlements;
using ShowUp.Core.Tests.ViewModels;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Tracking;

[TestClass]
public sealed class TakeBreakTests
{
    private static readonly DateOnly _start = new(2026, 11, 16);

    private readonly FakeTimeProvider _time = new();
    private readonly FakeCatalogService _catalog = new(
        TestCatalog.Program("p", 1, [.. Enumerable.Repeat("run", 20)]),
        TestCatalog.Program("q", 1, [.. Enumerable.Repeat("abs", 20)]));

    private readonly FakeSyncedSettings _settings = new();
    private readonly FakeEntitlementService _entitlements = new() { IsPro = true };
    private readonly FakeTrackingRepository _repository;
    private readonly ActiveEnrollmentService _service;

    public TakeBreakTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        GoTo(0);
        _repository = new(_time);
        _service = TestEnrollments.Create(_repository, _catalog, new WeakReferenceMessenger(), _settings, _entitlements);
    }

    private void GoTo(int day) => _time.AdjustTime(new DateTimeOffset(_start.AddDays(day).ToDateTime(new TimeOnly(18, 0)), TimeSpan.Zero));

    private async Task<Guid> StartAsync(string id = "p", TrackingMode mode = TrackingMode.Lenient, bool strikes = false)
    {
        var program = (await _catalog.GetProgramAsync(id))!;
        return (await _service.EnrollAsync(program, program.Tracks[0], _start, mode, strikes)).Id;
    }

    private async Task CrossAsync(Guid id, int days)
    {
        for (var day = 0; day < days; day++)
        {
            GoTo(day);
            await _service.CrossAsync(id, day, 0);
        }
    }

    private async Task<(Streaks Streaks, int Strikes, EnrollmentCalendar Calendar)> StateAsync(Guid id)
    {
        var active = (await _service.GetAsync(id))!;
        var completions = await _service.GetCompletionsAsync(id);
        var statuses = ProgressCalculator.Build(
            active.Track, (await _catalog.GetCatalogAsync()).WorkoutsById, active.Calendar, completions.Select(c => (c.DayIndex, c.SessionIndex)).ToHashSet());
        var rules = TrackingRules.For(active, _time);
        return (StreakCalculator.Of(statuses, rules), StrikeCalculator.Of(statuses, completions, rules).Count, active.Calendar);
    }

    [TestMethod]
    [DataRow(TrackingMode.Lenient)]
    [DataRow(TrackingMode.Strict)]
    public async Task TakeBreak_BackdatedOverMissedDays_KeepsStreakAndClearsTheirStrikes(TrackingMode mode)
    {
        var id = await StartAsync(mode: mode, strikes: true);
        await CrossAsync(id, 3);
        GoTo(5);
        // Lenient's grace day takes the first miss.
        (await StateAsync(id)).Strikes.Should().Be(mode == TrackingMode.Strict ? 2 : 1);

        await _service.TakeBreakAsync(_start.AddDays(3), null);

        var (streaks, strikes, calendar) = await StateAsync(id);
        streaks.Current.Should().Be(3);
        strikes.Should().Be(0);
        calendar.DateOf(3).Should().Be(_start.AddDays(6));
    }

    [TestMethod]
    public async Task OpenBreak_WeeksLater_NothingMissedAndNotStruckOut()
    {
        var id = await StartAsync(mode: TrackingMode.Strict, strikes: true);
        await CrossAsync(id, 3);
        GoTo(3);
        await _service.TakeBreakAsync(_start.AddDays(3), null);

        // No write in between: the cached calendar has to follow the date.
        GoTo(24);

        (await _service.StrikeOutAsync()).Should().BeEmpty();
        (await StateAsync(id)).Streaks.Current.Should().Be(3);
    }

    [TestMethod]
    public async Task EndBreak_Later_GoesOnTodayWithTheFirstUndoneDay()
    {
        var id = await StartAsync();
        await CrossAsync(id, 2);
        GoTo(2);
        await _service.TakeBreakAsync(_start.AddDays(2), null);
        GoTo(6);

        await _service.EndBreakAsync();

        var calendar = (await StateAsync(id)).Calendar;
        calendar.DateOf(2).Should().Be(_start.AddDays(6));
        calendar.Breaks.Should().Equal(new ScheduleBreak(_start.AddDays(2), _start.AddDays(5)));
    }

    [TestMethod]
    public async Task EndBreak_TheDayItStarted_LeavesNoBreak()
    {
        var id = await StartAsync();
        await _service.TakeBreakAsync(_start, null);

        await _service.EndBreakAsync();

        var calendar = (await StateAsync(id)).Calendar;
        calendar.Breaks.Should().BeEmpty();
        calendar.DateOf(0).Should().Be(_start);
    }

    [TestMethod]
    public async Task PlannedBreak_ItsEndPasses_GoesOnByItself()
    {
        var id = await StartAsync();
        await _service.TakeBreakAsync(_start, _start.AddDays(4));

        GoTo(5);

        var calendar = (await StateAsync(id)).Calendar;
        calendar.DayIndexOn(_start.AddDays(5)).Should().Be(0);
        calendar.CurrentBreak.Should().BeNull();
    }

    [TestMethod]
    public async Task TakeBreak_SeveralPrograms_CoversEachFromItsLastCross()
    {
        var p = await StartAsync("p");
        var q = await StartAsync("q");
        await CrossAsync(p, 4);
        GoTo(4);
        await _service.TakeBreakAsync(_start.AddDays(1), null);

        (await StateAsync(p)).Calendar.Breaks.Should().Equal(new ScheduleBreak(_start.AddDays(4), null));
        (await StateAsync(q)).Calendar.Breaks.Should().Equal(new ScheduleBreak(_start.AddDays(1), null));
    }

    [TestMethod]
    public async Task Offer_LongMissedStretch_ReachesBackAWeekAtMost()
    {
        await StartAsync();
        GoTo(12);

        var offer = (await _service.GetBreakOfferAsync())!;

        offer.Earliest.Should().Be(_start.AddDays(5));
        offer.Latest.Should().Be(_start.AddDays(12));
        offer.Missed.Should().Equal(Enumerable.Range(5, 7).Select(_start.AddDays));
        var act = () => _service.TakeBreakAsync(_start.AddDays(4), null);
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public async Task Offer_TodayCrossed_StartsTomorrow()
    {
        var id = await StartAsync();
        await CrossAsync(id, 1);

        var offer = (await _service.GetBreakOfferAsync())!;

        (offer.Earliest, offer.Latest).Should().Be((_start.AddDays(1), _start.AddDays(1)));
    }

    [TestMethod]
    public async Task Offer_AfterABreak_CountsItAndStartsBehindIt()
    {
        await StartAsync();
        await _service.TakeBreakAsync(_start, _start.AddDays(2));
        GoTo(5);

        var offer = (await _service.GetBreakOfferAsync())!;

        offer.Earliest.Should().Be(_start.AddDays(3));
        (offer.EarlierBreaks, offer.EarlierDays).Should().Be((1, 3));
    }

    [TestMethod]
    public async Task Offer_OnABreakOrWithoutPrograms_IsNull()
    {
        (await _service.GetBreakOfferAsync()).Should().BeNull();
        await StartAsync();
        await _service.TakeBreakAsync(_start, null);

        (await _service.GetBreakOfferAsync()).Should().BeNull();
    }

    [TestMethod]
    public async Task TakeBreak_StruckOutProgram_StaysEnded()
    {
        var id = await StartAsync(mode: TrackingMode.Strict, strikes: true);
        GoTo(4);
        (await _service.StrikeOutAsync()).Should().Equal(id);

        var act = () => _service.TakeBreakAsync(_start, null);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    // Strict, crossed on days 0-2, then nothing until today.
    private async Task<Guid> StrikeOutAsync(int today)
    {
        var id = await StartAsync(mode: TrackingMode.Strict, strikes: true);
        await CrossAsync(id, 3);
        GoTo(today);
        (await _service.StrikeOutAsync()).Should().Equal(id);
        return id;
    }

    [TestMethod]
    public async Task KeepStruckOut_SickOnAllThreeDays_GoesOnWithoutStrikes()
    {
        var id = await StrikeOutAsync(today: 6);
        var offer = (await _service.GetStruckOutBreakOfferAsync(id))!;
        offer.Earliest.Should().Be(_start.AddDays(3));
        offer.Missed.Should().Equal(_start.AddDays(3), _start.AddDays(4), _start.AddDays(5));
        offer.StrikesLeft!(_start.AddDays(3), _start.AddDays(5)).Should().Be(0);

        await _service.KeepStruckOutAsync(id, _start.AddDays(3), _start.AddDays(5));

        (await _service.StrikeOutAsync()).Should().BeEmpty();
        var (streaks, strikes, calendar) = await StateAsync(id);
        streaks.Current.Should().Be(3);
        strikes.Should().Be(0);
        calendar.DateOf(3).Should().Be(_start.AddDays(6));
    }

    [TestMethod]
    public async Task KeepStruckOut_BackBeforeTheLastMisses_KeepsThoseStrikes()
    {
        var id = await StrikeOutAsync(today: 8);

        await _service.KeepStruckOutAsync(id, _start.AddDays(3), _start.AddDays(5));

        (await _service.StrikeOutAsync()).Should().BeEmpty();
        (await StateAsync(id)).Strikes.Should().Be(2, "they were back on those two days");
        GoTo(10);
        (await _service.StrikeOutAsync()).Should().Equal([id], "the next missed day is the third");
        (await _service.GetStruckOutAsync())!.Program.Id.Should().Be(id);
    }

    [TestMethod]
    public async Task KeepStruckOut_StillThreeStrikes_RefusesAndStaysEnded()
    {
        var id = await StrikeOutAsync(today: 8);

        var act = () => _service.KeepStruckOutAsync(id, _start.AddDays(3), _start.AddDays(3));

        await act.Should().ThrowAsync<InvalidOperationException>();
        (await _service.GetAllAsync()).Should().BeEmpty();
        (await _settings.GetByPrefixAsync(ActiveEnrollmentService.BreakPrefix)).Should().BeEmpty();
    }

    [TestMethod]
    public async Task KeepStruckOut_InAZoneFurtherWest_StillCountsTheLastStrike()
    {
        // Struck out at 12:05 in Prague, when it's 6:05 in New York and the last missed day is still open there.
        _time.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("Europe/Prague"));
        var id = await StartAsync(mode: TrackingMode.Strict, strikes: true);
        await CrossAsync(id, 3);
        _time.AdjustTime(new DateTimeOffset(_start.AddDays(7).ToDateTime(new TimeOnly(11, 5)), TimeSpan.Zero));
        (await _service.StrikeOutAsync()).Should().Equal(id);
        _time.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("America/New_York"));

        var offer = (await _service.GetStruckOutBreakOfferAsync(id))!;
        offer.StrikesLeft!(_start.AddDays(3), _start.AddDays(3)).Should().Be(3);
        offer.StrikesLeft!(_start.AddDays(3), _start.AddDays(4)).Should().Be(2);
        var act = () => _service.KeepStruckOutAsync(id, _start.AddDays(3), _start.AddDays(3));

        await act.Should().ThrowAsync<InvalidOperationException>();
        (await _service.GetAllAsync()).Should().BeEmpty();
    }

    [TestMethod]
    public async Task KeepStruckOut_StillSick_WaitsUntilBack()
    {
        var id = await StrikeOutAsync(today: 6);

        await _service.KeepStruckOutAsync(id, _start.AddDays(3), null);
        GoTo(16);

        (await _service.StrikeOutAsync()).Should().BeEmpty();
        await _service.EndBreakAsync();
        (await StateAsync(id)).Calendar.DateOf(3).Should().Be(_start.AddDays(16));
    }

    [TestMethod]
    public async Task KeepStruckOut_AnotherProgramRunning_HoldsItBackToo()
    {
        var other = await StartAsync("q");
        var id = await StrikeOutAsync(today: 6);

        await _service.KeepStruckOutAsync(id, _start.AddDays(3), _start.AddDays(5));

        (await StateAsync(other)).Calendar.DateOf(3).Should().Be(_start.AddDays(6));
    }

    [TestMethod]
    public async Task StruckOutOffer_TooLongAgo_IsNull()
    {
        // A break reaches back a week, so days 3-6 stay strikes.
        var id = await StrikeOutAsync(today: 14);

        (await _service.GetStruckOutBreakOfferAsync(id)).Should().BeNull();
    }

    [TestMethod]
    public async Task StruckOutOffer_StartedAgain_IsNull()
    {
        var id = await StrikeOutAsync(today: 6);
        await _service.StartAgainAsync(id);

        (await _service.GetStruckOutBreakOfferAsync(id)).Should().BeNull();
    }

    [TestMethod]
    public async Task StruckOutOffer_FreeWithAnotherProgramRunning_IsNull()
    {
        await StartAsync("q");
        var id = await StrikeOutAsync(today: 6);
        _entitlements.IsPro = false;

        (await _service.GetStruckOutBreakOfferAsync(id)).Should().BeNull();
    }

    [TestMethod]
    public async Task UndoBreak_RightAway_PutsTheDaysBack()
    {
        var id = await StartAsync();
        GoTo(3);
        var undo = await _service.TakeBreakAsync(_start, null);

        await _service.UndoBreakAsync(undo);

        (await StateAsync(id)).Calendar.Breaks.Should().BeEmpty();
    }

    [TestMethod]
    public async Task UndoBreak_CrossedSince_Refuses()
    {
        var id = await StartAsync();
        GoTo(3);
        var undo = await _service.TakeBreakAsync(_start, _start.AddDays(2));
        await _service.CrossAsync(id, 0, 0);

        var act = () => _service.UndoBreakAsync(undo);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task Shift_OnABreak_Refuses()
    {
        var id = await StartAsync();
        await _service.TakeBreakAsync(_start, null);

        var act = () => _service.ShiftAsync(id, _start, 1);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task StoppedOnABreak_LaterOn_TheBreakEndsWithTheProgram()
    {
        var id = await StartAsync();
        await _service.TakeBreakAsync(_start, null);
        GoTo(2);
        await _service.EndAsync(id, EnrollmentEndReason.Abandoned);
        GoTo(15);

        var ended = (await _service.GetEndedAsync(id))!;

        ended.Calendar.Breaks.Should().Equal(new ScheduleBreak(_start, _start.AddDays(2)));
        ended.Calendar.DateOf(0).Should().Be(_start.AddDays(3));
    }

    [TestMethod]
    public async Task RemoveFromHistory_ProgramWithABreak_ForgetsTheBreak()
    {
        var id = await StartAsync();
        await _service.TakeBreakAsync(_start, null);
        await _service.EndAsync(id, EnrollmentEndReason.Abandoned);

        await _service.RemoveFromHistoryAsync(id);

        _settings.Values.Where(v => v.Key.StartsWith("break:")).Should().OnlyContain(v => v.Value == "removed");
    }

    [TestMethod]
    public async Task Reminders_OpenBreak_StayQuietUntilBack()
    {
        await StartAsync();
        await _service.TakeBreakAsync(_start, null);
        ReminderDayProvider provider = new(new ScheduleQuery(_service, _catalog), _catalog, new FakeStringLocalizer());

        var onBreak = await provider.LoadAsync(_start, 5);
        await _service.EndBreakAsync();
        var back = await provider.LoadAsync(_start, 5);

        Enumerable.Range(0, 5).Should().OnlyContain(d => onBreak(_start.AddDays(d)).Completed);
        back(_start).Should().Be(new ReminderDay(false, "Run", false));
    }

    [TestMethod]
    public async Task Reminders_PlannedBreak_StartAgainAfterIt()
    {
        await StartAsync();
        await _service.TakeBreakAsync(_start, _start.AddDays(1));
        ReminderDayProvider provider = new(new ScheduleQuery(_service, _catalog), _catalog, new FakeStringLocalizer());

        var day = await provider.LoadAsync(_start, 4);

        day(_start.AddDays(1)).Completed.Should().BeTrue();
        day(_start.AddDays(2)).Completed.Should().BeFalse();
    }
}
