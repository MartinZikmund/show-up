using System.Globalization;
using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Storage;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Tracking;

[TestClass]
public class TrackingRulesTests
{
    private static readonly DateOnly _today = new(2026, 12, 10);

    private static TrackingRules Rules(TrackingMode mode, int hour = 9, int minute = 0, int second = 0) =>
        new(new ModeTimeline(mode, []), _today.ToDateTime(new TimeOnly(hour, minute, second)), DayOfWeek.Monday);

    // One day per char from _today - (length - 1): 'x' done, '.' training not done, 'r' rest.
    private static IReadOnlyList<DayStatus> DaysEndingToday(string pattern) =>
        [.. pattern.Select((c, i) => new DayStatus(
            i,
            _today.AddDays(i - pattern.Length + 1),
            c == 'r' ? 0 : 1,
            c == 'x' ? new HashSet<int> { 0 } : new HashSet<int>(),
            c == 'r'))];

    [TestMethod]
    [DataRow(0, true)]
    [DataRow(-1, true)]
    [DataRow(-60, true)]
    [DataRow(1, false)]
    public void CanCross_Lenient_AnyDayUpToToday(int offset, bool expected)
    {
        Rules(TrackingMode.Lenient, hour: 18).CanCross(_today.AddDays(offset)).Should().Be(expected);
    }

    // A program of 6 daily workouts that started 3 days ago, then moved by 2 days from the given day on.
    private static (EnrollmentCalendar Calendar, IReadOnlyList<DayStatus> Days) Shifted(int fromOffset, params int[] crossed)
    {
        EnrollmentCalendar calendar = new(_today.AddDays(-3), 6, [new ScheduleShift(_today.AddDays(fromOffset), 2)]);
        return (calendar, [.. Enumerable.Range(0, 6).Select(i => new DayStatus(i, calendar.DateOf(i), 1, crossed.Contains(i) ? new HashSet<int> { 0 } : new HashSet<int>(), false))]);
    }

    [TestMethod]
    [DataRow(TrackingMode.Lenient, 0, true, DisplayName = "Lenient, shifted today")]
    [DataRow(TrackingMode.Lenient, -2, true, DisplayName = "Lenient, days land in the past: they can still be crossed")]
    [DataRow(TrackingMode.Strict, 0, true, DisplayName = "Strict, shifted today")]
    [DataRow(TrackingMode.Strict, -1, true, DisplayName = "Strict, a day lands on yesterday before noon")]
    [DataRow(TrackingMode.Strict, -2, false, DisplayName = "Strict, a day lands on a closed date")]
    public void CanRemoveLatestShift_NothingCrossed_DependsOnWhereTheDaysLand(TrackingMode mode, int fromOffset, bool expected)
    {
        var (calendar, days) = Shifted(fromOffset);

        Rules(mode).CanRemoveLatestShift(calendar, days).Should().Be(expected);
    }

    [TestMethod]
    [DataRow(2, true, DisplayName = "Crossed before the shift: never moved")]
    [DataRow(3, false, DisplayName = "Crossed after it moved")]
    public void CanRemoveLatestShift_CrossedDay_MustNotMove(int crossedDay, bool expected)
    {
        var (calendar, days) = Shifted(0, crossedDay);

        Rules(TrackingMode.Lenient).CanRemoveLatestShift(calendar, days).Should().Be(expected);
    }

    [TestMethod]
    [DataRow(-2, false)]
    [DataRow(-1, true)]
    public void CanRemoveLatestShift_ThreeStrikes_NeverMakesAStrike(int fromOffset, bool expected)
    {
        var (calendar, days) = Shifted(fromOffset);
        TrackingRules rules = new(new ModeTimeline(TrackingMode.Lenient, []), _today.ToDateTime(new TimeOnly(9, 0)), DayOfWeek.Monday, _today.AddDays(-3));

        rules.CanRemoveLatestShift(calendar, days).Should().Be(expected);
    }

    [TestMethod]
    public void CanRemoveLatestShift_NeverShifted_IsFalse() =>
        Rules(TrackingMode.Lenient).CanRemoveLatestShift(new(_today, 1, []), DaysEndingToday(".")).Should().BeFalse();

    [TestMethod]
    [DataRow(0, 23, 59, 59, true)]
    [DataRow(-1, 0, 0, 0, true)]
    [DataRow(-1, 11, 59, 59, true)]
    [DataRow(-1, 12, 0, 0, false)]
    [DataRow(-1, 18, 0, 0, false)]
    [DataRow(-2, 0, 0, 0, false)]
    [DataRow(1, 9, 0, 0, false)]
    public void CanCross_Strict_TodayAndYesterdayUntilNoon(int offset, int hour, int minute, int second, bool expected)
    {
        Rules(TrackingMode.Strict, hour, minute, second).CanCross(_today.AddDays(offset)).Should().Be(expected);
    }

    [TestMethod]
    public void CanCross_SwitchedToStrictToday_EarlierLenientDaysStayCrossable()
    {
        var modes = new ModeTimeline(TrackingMode.Lenient, []).SwitchTo(TrackingMode.Strict, _today, _today.AddDays(-20));
        TrackingRules rules = new(modes, _today.ToDateTime(new TimeOnly(15, 0)), DayOfWeek.Monday);

        rules.CanCross(_today.AddDays(-5)).Should().BeTrue("that day was lenient and keeps its rules");
        rules.Mode.Should().Be(TrackingMode.Strict);
    }

    [TestMethod]
    public void CanCross_SwitchedToLenientToday_EarlierStrictDaysStayLocked()
    {
        var modes = new ModeTimeline(TrackingMode.Strict, []).SwitchTo(TrackingMode.Lenient, _today, _today.AddDays(-20));
        TrackingRules rules = new(modes, _today.ToDateTime(new TimeOnly(9, 0)), DayOfWeek.Monday);

        rules.CanCross(_today.AddDays(-5)).Should().BeFalse("a missed strict day stays missed");
        rules.CanCross(_today).Should().BeTrue();
    }

    [TestMethod]
    [DataRow(0, 30, true)]   // 09:30 UTC = 11:30 CEST, before noon
    [DataRow(1, 30, false)]  // 10:30 UTC = 12:30 CEST
    public void For_DaylightSavingStartDay_NoonIsLocalWallClock(int extraHour, int minute, bool expected)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Prague", out var prague))
        {
            Assert.Inconclusive("No Europe/Prague time zone on this machine.");
        }

        // 2027-03-28: clocks jump from 02:00 to 03:00 in Prague, so the offset is +2 by noon.
        FakeTimeProvider time = new(new DateTimeOffset(2027, 3, 28, 9 + extraHour, minute, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(prague);
        EnrollmentEntity enrollment = new() { Mode = TrackingMode.Strict, StartDate = new DateOnly(2027, 3, 1) };

        var rules = TrackingRules.For(enrollment, time, CultureInfo.GetCultureInfo("cs-CZ"));

        rules.Today.Should().Be(new DateOnly(2027, 3, 28));
        rules.CanCross(new DateOnly(2027, 3, 27)).Should().Be(expected);
    }

    [TestMethod]
    public void CanShift_StrictWithMissedDayBehindToday_IsFalse()
    {
        Rules(TrackingMode.Strict).CanShift(DaysEndingToday("x.x.")).Should().BeFalse();
    }

    [TestMethod]
    public void CanShift_StrictWithOnlyYesterdayOpenBeforeNoon_IsTrue()
    {
        Rules(TrackingMode.Strict, hour: 11).CanShift(DaysEndingToday("xx..")).Should().BeTrue("yesterday can still be crossed until noon");
    }

    [TestMethod]
    public void CanShift_StrictYesterdayAfterNoon_IsFalse()
    {
        Rules(TrackingMode.Strict, hour: 12).CanShift(DaysEndingToday("xx..")).Should().BeFalse();
    }

    [TestMethod]
    public void CanShift_SwitchedFromStrictToLenient_MissedStrictDayNoLongerBlocks()
    {
        var modes = new ModeTimeline(TrackingMode.Strict, []).SwitchTo(TrackingMode.Lenient, _today, _today.AddDays(-10));
        TrackingRules rules = new(modes, _today.ToDateTime(new TimeOnly(9, 0)), DayOfWeek.Monday);

        rules.CanShift(DaysEndingToday("x.x.")).Should().BeTrue();
    }

    [TestMethod]
    public void CanShift_StrictWithNothingMissed_IsTrue()
    {
        Rules(TrackingMode.Strict).CanShift(DaysEndingToday("xrx.")).Should().BeTrue("rest days and today never block");
    }

    [TestMethod]
    public void CanShift_LenientWithMissedDays_IsTrue()
    {
        Rules(TrackingMode.Lenient).CanShift(DaysEndingToday("....")).Should().BeTrue();
    }

    [TestMethod]
    public void CanShift_StrictWithMissOnlyBeforeTheSwitch_IsTrue()
    {
        var modes = new ModeTimeline(TrackingMode.Lenient, []).SwitchTo(TrackingMode.Strict, _today.AddDays(-1), _today.AddDays(-10));
        TrackingRules rules = new(modes, _today.ToDateTime(new TimeOnly(9, 0)), DayOfWeek.Monday);

        rules.CanShift(DaysEndingToday(".xx.")).Should().BeTrue("the miss was on a lenient day, which can still be crossed");
    }

    [TestMethod]
    public void OffersCatchUp_OnlyLenient()
    {
        Rules(TrackingMode.Lenient).OffersCatchUp.Should().BeTrue();
        Rules(TrackingMode.Strict).OffersCatchUp.Should().BeFalse();
    }

    [TestMethod]
    [DataRow("2026-12-10T09:00", "2026-12-10T12:00")]
    [DataRow("2026-12-10T11:59:59", "2026-12-10T12:00")]
    [DataRow("2026-12-10T12:00", "2026-12-11T00:00")]
    [DataRow("2026-12-31T18:00", "2027-01-01T00:00")]
    public void NextBoundary_IsNoonOrMidnight(string now, string expected)
    {
        TrackingRules.NextBoundary(DateTime.Parse(now, CultureInfo.InvariantCulture))
            .Should().Be(DateTime.Parse(expected, CultureInfo.InvariantCulture));
    }

    [TestMethod]
    [DataRow("2026-12-10T11:00", "2026-12-10T12:00", true)]
    [DataRow("2026-12-10T09:00", "2026-12-10T11:59", false)]
    [DataRow("2026-12-10T12:30", "2026-12-10T23:00", false)]
    [DataRow("2026-12-10T23:00", "2026-12-11T00:10", true)]
    [DataRow("2026-12-10T12:30", "2026-12-12T08:00", true)]
    public void CrossedBoundary_NoonOrMidnightInBetween(string from, string to, bool expected)
    {
        TrackingRules.CrossedBoundary(DateTime.Parse(from, CultureInfo.InvariantCulture), DateTime.Parse(to, CultureInfo.InvariantCulture))
            .Should().Be(expected);
    }

    [TestMethod]
    public void UntilNextBoundary_Utc_IsWallClockDifference()
    {
        TrackingRules.UntilNextBoundary(new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero), TimeZoneInfo.Utc)
            .Should().Be(TimeSpan.FromHours(2));
    }

    [TestMethod]
    [DataRow("2027-03-28T00:00:00Z", 10)] // 01:00 CET; clocks jump to 03:00, noon CEST is 10:00 UTC
    [DataRow("2027-10-31T00:00:00Z", 11)] // 02:00 CEST; clocks fall back to 02:00 CET, noon CET is 11:00 UTC
    public void UntilNextBoundary_DaylightSavingDay_IsRealTime(string utcNow, int hours)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Prague", out var prague))
        {
            Assert.Inconclusive("No Europe/Prague time zone on this machine.");
        }

        var now = DateTimeOffset.Parse(utcNow, CultureInfo.InvariantCulture);

        TrackingRules.UntilNextBoundary(now, prague).Should().Be(TimeSpan.FromHours(hours));
    }

    [TestMethod]
    [DataRow(DayOfWeek.Monday, "2026-12-13", "2026-12-07")]  // Sunday ends a Monday-first week
    [DataRow(DayOfWeek.Sunday, "2026-12-13", "2026-12-13")]  // and starts a Sunday-first one
    [DataRow(DayOfWeek.Monday, "2027-01-01", "2026-12-28")]  // a week across New Year is one week
    public void WeekOf_FollowsFirstDayOfWeek(DayOfWeek first, string date, string expected)
    {
        TrackingRules rules = new(new ModeTimeline(TrackingMode.Lenient, []), _today.ToDateTime(TimeOnly.MinValue), first);

        rules.WeekOf(DateOnly.Parse(date, CultureInfo.InvariantCulture)).Should().Be(DateOnly.Parse(expected, CultureInfo.InvariantCulture));
    }
}
