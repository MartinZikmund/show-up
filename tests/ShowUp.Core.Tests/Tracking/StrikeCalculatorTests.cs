using System.Globalization;
using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Storage;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Tracking;

[TestClass]
public class StrikeCalculatorTests
{
    // A Tuesday; weeks start on Monday, so days 0-5 are one week and day 6 (Monday) starts the next.
    private static readonly DateOnly _start = new(2026, 12, 1);

    // 'x' crossed on its day, 'l' crossed three days late, '.' training not done, 'r' rest, 'h' half of two required sessions
    private static IReadOnlyList<DayStatus> Days(string pattern) =>
        [.. pattern.Select((c, i) => Status(i, _start.AddDays(i), c))];

    private static IReadOnlyList<CompletedSession> Crosses(string pattern) =>
        [.. pattern.Select((c, i) => (c, i)).Where(p => p.c is 'x' or 'h' or 'l').Select(p => Cross(p.i, p.c == 'l' ? Day(p.i + 3) : Day(p.i)))];

    private static CompletedSession Cross(int dayIndex, DateOnly on, int hour = 18, int minute = 0, int session = 0) =>
        new(dayIndex, session, Guid.NewGuid(), on, CompletedAt: new DateTimeOffset(on.ToDateTime(new TimeOnly(hour, minute)), TimeSpan.Zero), OffsetMinutes: 0);

    private static StrikeTally Of(string pattern, TrackingRules rules) => StrikeCalculator.Of(Days(pattern), Crosses(pattern), rules);

    private static DayStatus Status(int index, DateOnly date, char c) => new(
        index,
        date,
        c == 'r' ? 0 : c == 'h' ? 2 : 1,
        c is 'x' or 'h' or 'l' ? new HashSet<int> { 0 } : new HashSet<int>(),
        c == 'r');

    private static DateOnly Day(int i) => _start.AddDays(i);

    private static TrackingRules Rules(ModeTimeline modes, int today, int hour = 18, int since = 0) =>
        new(modes, Day(today).ToDateTime(new TimeOnly(hour, 0)), DayOfWeek.Monday, Day(since));

    private static TrackingRules Strict(int today, int hour = 18, int since = 0) =>
        Rules(new(TrackingMode.Strict, []), today, hour, since);

    private static TrackingRules Lenient(int today, int hour = 18, int since = 0) =>
        Rules(new(TrackingMode.Lenient, []), today, hour, since);

    [TestMethod]
    public void Of_StrikesOff_CountsNothing()
    {
        TrackingRules rules = new(new(TrackingMode.Strict, []), Day(4).ToDateTime(new TimeOnly(18, 0)), DayOfWeek.Monday);

        Of("....", rules).Count.Should().Be(0);
    }

    [TestMethod]
    public void Of_StrictMissedDayClosed_IsAStrike()
    {
        var strikes = Of("x.xx", Strict(3));

        strikes.Count.Should().Be(1);
        strikes.NumberOf(1).Should().Be(1);
        strikes.NumberOf(2).Should().Be(0);
    }

    [TestMethod]
    [DataRow(11, 0)]
    [DataRow(12, 1)]
    public void Of_StrictYesterday_StrikesAtNoon(int hour, int expected)
    {
        Of("x..", Strict(2, hour)).Count.Should().Be(expected, "today is open, yesterday closes at noon");
    }

    [TestMethod]
    public void Of_TodayNotDone_IsNeverAStrike()
    {
        Of("x.", Strict(1)).Count.Should().Be(0);
        Of("x.", Lenient(1)).Count.Should().Be(0);
    }

    [TestMethod]
    public void Of_FutureDays_AreIgnored()
    {
        Of("x....", Strict(1)).Count.Should().Be(0);
    }

    [TestMethod]
    public void Of_LenientFirstMissOfTheWeek_IsGraced()
    {
        Of("x.xx", Lenient(3)).Count.Should().Be(0);
    }

    [TestMethod]
    public void Of_LenientSecondMissOfTheWeek_IsAStrike()
    {
        var strikes = Of("x.x.x", Lenient(4));

        strikes.Count.Should().Be(1);
        strikes.Days[0].DayIndex.Should().Be(3, "day 1 used the week's grace");
    }

    [TestMethod]
    public void Of_LenientMissesInTwoWeeks_AreBothGraced()
    {
        // Day 1 is a Wednesday, day 7 the next Tuesday.
        Of("x.xxxxx.x", Lenient(8)).Count.Should().Be(0);
    }

    [TestMethod]
    public void Of_RestAndAllOptionalDays_NeverStrike()
    {
        DayStatus[] days =
        [
            Status(0, Day(0), 'r'),
            new(1, Day(1), 1, new HashSet<int>(), false, new HashSet<int> { 0 }),
            Status(2, Day(2), 'x'),
        ];

        StrikeCalculator.Of(days, [Cross(2, Day(2))], Strict(2)).Count.Should().Be(0);
    }

    [TestMethod]
    public void Of_HalfDoneDay_IsAStrike()
    {
        Of("xhx", Strict(2)).Count.Should().Be(1);
    }

    [TestMethod]
    public void Of_DaysBeforeStrikesWereOn_DontCount()
    {
        Of("...xx", Strict(4, since: 3)).Count.Should().Be(0);
    }

    [TestMethod]
    public void Of_LenientMissBeforeStrikesWereOn_DoesNotSpendTheGrace()
    {
        // Day 1 was missed before strikes were on: it counts for nothing, so day 2 is the week's graced miss.
        Of("x..x", Lenient(3, since: 2)).Count.Should().Be(0);
        Of("x...x", Lenient(4, since: 2)).Days.Select(d => d.DayIndex).Should().Equal(3);
    }

    [TestMethod]
    public void Of_LenientThenStrict_EachDayKeepsItsMode()
    {
        // Lenient before day 3: day 1 is graced. Strict from day 3: day 3 is a strike, no grace.
        ModeTimeline modes = new(TrackingMode.Strict, [new(TrackingMode.Lenient, Day(3))]);

        Of("x.x.x", Rules(modes, 4)).Days.Select(d => d.DayIndex).Should().Equal(3);
    }

    [TestMethod]
    public void Of_StrictThenLenient_EarlierStrictMissStaysAStrike()
    {
        ModeTimeline modes = new(TrackingMode.Lenient, [new(TrackingMode.Strict, Day(3))]);

        // Day 1 was strict: a strike. Day 4 is lenient and the week's grace is still unused by a lenient day.
        Of("x.xx.x", Rules(modes, 5)).Days.Select(d => d.DayIndex).Should().Equal(1);
    }

    [TestMethod]
    public void Of_ExactlyThree_StrikesOut()
    {
        var strikes = Of("x...x", Strict(4));

        strikes.IsStruckOut.Should().BeTrue();
        strikes.Final!.DayIndex.Should().Be(3);
    }

    [TestMethod]
    public void Of_Two_IsNotOutYet()
    {
        var strikes = Of("x..x", Strict(3));

        strikes.Count.Should().Be(2);
        strikes.IsStruckOut.Should().BeFalse();
        strikes.Final.Should().BeNull();
    }

    [TestMethod]
    public void Of_MoreThanThree_ShowsThreeAndTheThirdIsFinal()
    {
        var strikes = Of("......", Strict(5));

        strikes.Count.Should().Be(5);
        strikes.Shown.Should().Be(3);
        strikes.Final!.DayIndex.Should().Be(2);
    }

    [TestMethod]
    public void Of_ShiftedSchedule_KeepsPastMisses()
    {
        // Days 1 and 2 were missed; the rest is pushed back three days from today (day 3).
        EnrollmentCalendar calendar = new(_start, 6, [new(Day(3), 3)]);
        var days = Enumerable.Range(0, 6).Select(i => Status(i, calendar.DateOf(i), i == 0 ? 'x' : '.')).ToList();

        StrikeCalculator.Of(days, [Cross(0, Day(0))], Strict(3)).Days.Select(d => d.DayIndex).Should().Equal(1, 2);
    }

    [TestMethod]
    public void Of_LenientLateCross_KeepsTheStrike()
    {
        // Day 1 used the week's grace; day 2 was crossed three days late: done, but still a strike.
        var days = Days("x.lxx");

        var strikes = StrikeCalculator.Of(days, Crosses("x.lxx"), Lenient(5));

        days[2].Progress.Should().Be(DayProgress.Complete);
        strikes.Days.Select(d => d.DayIndex).Should().Equal(2);
    }

    [TestMethod]
    public void Of_LenientLateCross_FirstMissOfTheWeekIsStillGraced()
    {
        StrikeCalculator.Of(Days("xlx"), Crosses("xlx"), Lenient(4)).Count.Should().Be(0);
    }

    [TestMethod]
    [DataRow(11, 59, 0)]
    [DataRow(12, 0, 0)]
    [DataRow(12, 1, 1)]
    public void Of_CrossedTheNextDay_IsOnTimeUntilNoon(int hour, int minute, int expected)
    {
        DayStatus[] days = [Status(0, Day(0), 'x'), Status(1, Day(1), 'x')];
        CompletedSession[] crosses = [Cross(0, Day(0)), Cross(1, Day(2), hour, minute)];

        // Strict and lenient alike; day 0 spends the lenient grace first so day 1 can strike.
        StrikeCalculator.Of(days, crosses, Strict(3)).Count.Should().Be(expected);
        StrikeCalculator.Of([Status(0, Day(0), '.'), .. days[1..]], crosses[1..], Lenient(3)).Count.Should().Be(expected);
    }

    [TestMethod]
    public void Of_LenientDayNotCrossed_StrikesAtNoonTheNextDay()
    {
        // Day 0 is graced; day 1 (yesterday) closes at noon today in lenient too.
        Of("..", Lenient(2, hour: 11)).Count.Should().Be(0);
        Of("..", Lenient(2, hour: 12)).Count.Should().Be(1);
    }

    [TestMethod]
    public void Of_BackfilledCrosses_NeverStrike()
    {
        // Catch-up and an added finished program stamp the cross when it's made, long after the day: it was done before the app.
        CompletedSession[] crosses = [.. Enumerable.Range(0, 3).Select(i => Cross(i, Day(10)) with { Backfilled = true })];

        StrikeCalculator.Of(Days("xxx"), crosses, Strict(10)).Count.Should().Be(0);
    }

    [TestMethod]
    public void AfterUncross_DayStillOpen_AddsNothing()
    {
        // Yesterday before noon, in either mode.
        StrikeCalculator.AfterUncross(Days("xxx"), Crosses("xxx"), Strict(2, hour: 11), 1, 0).Count.Should().Be(0);
        StrikeCalculator.AfterUncross(Days("x.xx"), Crosses("x.xx"), Lenient(3, hour: 11), 2, 0).Count.Should().Be(0);
    }

    [TestMethod]
    public void AfterUncross_ThenCrossedAgain_StaysAStrike()
    {
        // Uncrossed after its cut-off and crossed again: the new cross is late.
        var days = Days("xxx");
        CompletedSession[] recrossed = [Cross(0, Day(0)), Cross(1, Day(2)), Cross(2, Day(2))];

        StrikeCalculator.Of(days, recrossed, Strict(2)).Days.Select(d => d.DayIndex).Should().Equal(1);
    }

    [TestMethod]
    [DataRow(9, 59, 0)]  // 09:59 UTC = 11:59 CEST
    [DataRow(10, 1, 1)]  // 10:01 UTC = 12:01 CEST
    public void Of_DaylightSavingStartDay_LateCrossJudgedByLocalNoon(int hour, int minute, int expected)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Prague", out var prague))
        {
            Assert.Inconclusive("No Europe/Prague time zone on this machine.");
        }

        // 2027-03-28: clocks jump from 02:00 to 03:00 in Prague; Saturday the 27th is crossed the next day.
        FakeTimeProvider time = new(new DateTimeOffset(2027, 3, 28, 16, 0, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(prague);
        DateOnly day = new(2027, 3, 27);
        CompletedSession cross = new(0, 0, Guid.NewGuid(), day.AddDays(1), CompletedAt: new DateTimeOffset(2027, 3, 28, hour, minute, 0, TimeSpan.Zero), OffsetMinutes: 120);

        var rules = TrackingRules.For(new ModeTimeline(TrackingMode.Strict, []), time, CultureInfo.GetCultureInfo("cs-CZ"), day);

        StrikeCalculator.Of([Status(0, day, 'x')], [cross], rules).Count.Should().Be(expected);
    }

    [TestMethod]
    [DataRow(11, 30, 0)]
    [DataRow(12, 1, 1)]
    public void Of_CrossedInNewYork_IsJudgedOnNewYorkTimeWhereverItsCounted(int hour, int minute, int expected)
    {
        // Crossed at 11:30 or 12:01 the next day in New York (UTC-5), counted on a device in Prague.
        var nextDay = Day(1).ToDateTime(new TimeOnly(hour, minute));
        CompletedSession cross = new(0, 0, Guid.NewGuid(), Day(1), CompletedAt: new DateTimeOffset(nextDay, TimeSpan.FromHours(-5)), OffsetMinutes: -300);
        TrackingRules prague = new(new(TrackingMode.Strict, []), Day(3).ToDateTime(new TimeOnly(9, 0)), DayOfWeek.Monday, Day(0));

        StrikeCalculator.Of([Status(0, Day(0), 'x')], [cross], prague).Count.Should().Be(expected);
    }

    [TestMethod]
    [DataRow(1, 0)]
    [DataRow(2, 1)]
    public void Of_CrossWithoutAnOffset_InTimeWhenMadeByTheNextDay(int crossedOn, int expected)
    {
        // Rows from before offsets were stored get the benefit of the doubt.
        CompletedSession cross = new(0, 0, Guid.NewGuid(), Day(crossedOn), CompletedAt: new DateTimeOffset(Day(crossedOn).ToDateTime(new TimeOnly(23, 0)), TimeSpan.Zero));

        StrikeCalculator.Of([Status(0, Day(0), 'x')], [cross], Strict(3)).Count.Should().Be(expected);
    }

    [TestMethod]
    [DataRow("cs-CZ")]
    [DataRow("en-US")]
    public void Of_StoredWeekStart_EveryCultureCountsAlike(string culture)
    {
        // Day 5 is a Sunday, day 6 a Monday. Monday weeks (stored): one graced miss in each week, no strike.
        DateOnly sunday = new(2026, 12, 6);
        DayStatus[] days = [Status(0, sunday, '.'), Status(1, sunday.AddDays(1), '.')];
        EnrollmentEntity enrollment = new() { Mode = TrackingMode.Lenient, StartDate = sunday, StrikesSince = sunday, WeekStart = DayOfWeek.Monday };
        FakeTimeProvider time = new(new DateTimeOffset(sunday.AddDays(3).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);

        var rules = TrackingRules.For(enrollment, time, CultureInfo.GetCultureInfo(culture));

        StrikeCalculator.Of(days, [], rules).Count.Should().Be(0);
        StreakCalculator.Walk(days, rules).Count(d => d.Outcome == DayOutcome.Graced).Should().Be(2, "the streak's grace agrees");
    }

    [TestMethod]
    public void Of_NoStoredWeekStart_FallsBackToTheCulture()
    {
        DateOnly sunday = new(2026, 12, 6);
        DayStatus[] days = [Status(0, sunday, '.'), Status(1, sunday.AddDays(1), '.')];
        EnrollmentEntity enrollment = new() { Mode = TrackingMode.Lenient, StartDate = sunday, StrikesSince = sunday };
        FakeTimeProvider time = new(new DateTimeOffset(sunday.AddDays(3).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);

        StrikeCalculator.Of(days, [], TrackingRules.For(enrollment, time, CultureInfo.GetCultureInfo("en-US"))).Count.Should().Be(1, "Sunday weeks: one week, two misses");
    }

    [TestMethod]
    public void Of_Paused_DaysWhileReadOnlyNeverCount()
    {
        StrikeState state = new(Day(0), PausedOn: Day(2), Carried: [1]);
        TrackingRules rules = new(new(TrackingMode.Strict, []), Day(6).ToDateTime(new TimeOnly(18, 0)), DayOfWeek.Monday, state);

        StrikeCalculator.Of(Days("x.....x"), Crosses("x.....x"), rules).Days.Select(d => d.DayIndex).Should().Equal(1);
    }

    [TestMethod]
    public void Of_Resumed_CarriedStrikesStayAndNewOnesAdd()
    {
        StrikeState state = new(Day(4), Carried: [1]);
        TrackingRules rules = new(new(TrackingMode.Strict, []), Day(6).ToDateTime(new TimeOnly(18, 0)), DayOfWeek.Monday, state);

        StrikeCalculator.Of(Days("x.....x"), Crosses("x.....x"), rules).Days.Select(d => d.DayIndex).Should().Equal(1, 4, 5);
    }

    [TestMethod]
    public void AfterUncross_PastStrictDay_AddsAStrike()
    {
        var days = Days("xxx");

        StrikeCalculator.Of(days, Crosses("xxx"), Strict(2)).Count.Should().Be(0);
        StrikeCalculator.AfterUncross(days, Crosses("xxx"), Strict(2), 1, 0).Days.Select(d => d.DayIndex).Should().Equal(1);
    }

    [TestMethod]
    public void AfterUncross_Today_AddsNothing()
    {
        StrikeCalculator.AfterUncross(Days("xxx"), Crosses("xxx"), Strict(2), 2, 0).Count.Should().Be(0);
    }

    [TestMethod]
    public void AfterUncross_LenientEarlierDay_MovesTheGraceAndStrikesTheLaterMiss()
    {
        // Day 1 was the week's graced miss; uncrossing day 0 makes day 0 the first miss, so day 1 strikes.
        var days = Days("x.x");

        StrikeCalculator.Of(days, Crosses("x.x"), Lenient(2)).Count.Should().Be(0);
        StrikeCalculator.AfterUncross(days, Crosses("x.x"), Lenient(2), 0, 0).Days.Select(d => d.DayIndex).Should().Equal(1);
    }

    [TestMethod]
    public void AfterUncross_IntoTheThird_StrikesOut()
    {
        StrikeCalculator.AfterUncross(Days("x..xx"), Crosses("x..xx"), Strict(4), 3, 0).IsStruckOut.Should().BeTrue();
    }

    [TestMethod]
    [DataRow(9, 59, 0)]  // 09:59 UTC = 11:59 CEST
    [DataRow(10, 0, 1)]  // 10:00 UTC = 12:00 CEST
    public void Of_DaylightSavingStartDay_StrikesAtLocalNoon(int hour, int minute, int expected)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Prague", out var prague))
        {
            Assert.Inconclusive("No Europe/Prague time zone on this machine.");
        }

        // 2027-03-28: clocks jump from 02:00 to 03:00 in Prague.
        FakeTimeProvider time = new(new DateTimeOffset(2027, 3, 28, hour, minute, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(prague);
        DateOnly start = new(2027, 3, 26);
        DayStatus[] days = [Status(0, start, 'x'), Status(1, start.AddDays(1), '.'), Status(2, start.AddDays(2), '.')];

        var rules = TrackingRules.For(new ModeTimeline(TrackingMode.Strict, []), time, CultureInfo.GetCultureInfo("cs-CZ"), start);

        StrikeCalculator.Of(days, [Cross(0, start)], rules).Count.Should().Be(expected);
    }
}
