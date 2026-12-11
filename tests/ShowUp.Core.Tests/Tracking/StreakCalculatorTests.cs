using AwesomeAssertions;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Tracking;

[TestClass]
public class StreakCalculatorTests
{
    // A Tuesday.
    private static readonly DateOnly _start = new(2026, 12, 1);

    // 'x' done, '.' training not done, 'r' rest
    private static IReadOnlyList<DayStatus> Days(string pattern, DateOnly? start = null) =>
        [.. pattern.Select((c, i) => new DayStatus(
            i,
            (start ?? _start).AddDays(i),
            c == 'r' ? 0 : 1,
            c == 'x' ? new HashSet<int> { 0 } : new HashSet<int>(),
            c == 'r'))];

    private static DateOnly Day(int i) => _start.AddDays(i);

    private static TrackingRules Rules(TrackingMode mode, DateOnly today, int hour = 18, DayOfWeek first = DayOfWeek.Monday) =>
        new(new ModeTimeline(mode, []), today.ToDateTime(new TimeOnly(hour, 0)), first);

    private static TrackingRules Strict(int today) => Rules(TrackingMode.Strict, Day(today));

    private static TrackingRules Lenient(int today) => Rules(TrackingMode.Lenient, Day(today));

    [TestMethod]
    public void Current_TodayPending_DoesNotBreak()
    {
        StreakCalculator.Current(Days("xx."), Strict(2)).Should().Be(2);
    }

    [TestMethod]
    public void Current_TodayDone_Counts()
    {
        StreakCalculator.Current(Days("xxx"), Strict(2)).Should().Be(3);
    }

    [TestMethod]
    public void Current_UncrossedRestDayBetween_KeepsCounting()
    {
        StreakCalculator.Current(Days("xrx"), Strict(2)).Should().Be(2);
    }

    [TestMethod]
    public void Current_StrictMissedTrainingDay_Breaks()
    {
        StreakCalculator.Current(Days("xx.x"), Strict(3)).Should().Be(1);
    }

    [TestMethod]
    public void Current_FutureDays_AreIgnored()
    {
        StreakCalculator.Current(Days("xxxx"), Strict(1)).Should().Be(2);
    }

    [TestMethod]
    public void Longest_TwoRuns_ReturnsLonger()
    {
        StreakCalculator.Longest(Days("xx.xxxrx"), Strict(7)).Should().Be(4);
    }

    [TestMethod]
    public void Longest_NoneDone_IsZero()
    {
        StreakCalculator.Longest(Days("..."), Lenient(2)).Should().Be(0);
    }

    [TestMethod]
    public void Current_OptionalSessionSkipped_StillCounts()
    {
        DayStatus[] days =
        [
            new(0, _start, 2, new HashSet<int> { 0 }, false, new HashSet<int> { 1 }),
            new(1, _start.AddDays(1), 2, new HashSet<int> { 0 }, false, new HashSet<int> { 1 }),
        ];

        StreakCalculator.Current(days, Strict(1)).Should().Be(2);
    }

    [TestMethod]
    public void Current_AllOptionalDayUndone_ActsLikeRest()
    {
        DayStatus[] days =
        [
            new(0, _start, 1, new HashSet<int> { 0 }, false),
            new(1, _start.AddDays(1), 1, new HashSet<int>(), false, new HashSet<int> { 0 }),
            new(2, _start.AddDays(2), 1, new HashSet<int> { 0 }, false),
        ];

        StreakCalculator.Current(days, Strict(2)).Should().Be(2);
        StreakCalculator.Longest(days, Strict(2)).Should().Be(2);
    }

    [TestMethod]
    public void Current_LenientOneMissInAWeek_KeepsTheStreak()
    {
        // The graced day keeps the run alive but doesn't add to it.
        StreakCalculator.Current(Days("xx.x"), Lenient(3)).Should().Be(3);
    }

    [TestMethod]
    public void Current_LenientSecondMissInTheSameWeek_Breaks()
    {
        var streaks = StreakCalculator.Of(Days("x.x.x"), Lenient(4));

        streaks.Current.Should().Be(1);
        streaks.Longest.Should().Be(2);
    }

    [TestMethod]
    public void Current_LenientUnusedGrace_IsNotCarriedOver()
    {
        // Week 1 (Tue-Sun) clean, week 2 misses Monday and Wednesday: only one of those is graced.
        StreakCalculator.Current(Days("xxxxxx" + ".x.xxxx"), Lenient(12)).Should().Be(4);
    }

    [TestMethod]
    public void Current_LenientOneMissEveryWeek_EachIsGraced()
    {
        StreakCalculator.Current(Days("xx.xxxx" + "xx.xxxx"), Lenient(13)).Should().Be(12);
    }

    [TestMethod]
    public void Current_StrictYesterdayOpenBeforeNoon_DoesNotBreakYet()
    {
        StreakCalculator.Current(Days("xx.x"), Rules(TrackingMode.Strict, Day(3), hour: 11)).Should().Be(3);
        StreakCalculator.Current(Days("xx.x"), Rules(TrackingMode.Strict, Day(3), hour: 12)).Should().Be(1);
    }

    [TestMethod]
    public void Current_SundayAndMondayMissed_DependsOnTheCulturesFirstDay()
    {
        // Dec 6 is a Sunday, Dec 7 a Monday.
        var days = Days("xxxxx..x");

        StreakCalculator.Current(days, Rules(TrackingMode.Lenient, Day(7), first: DayOfWeek.Monday)).Should().Be(6, "two weeks, one grace each");
        StreakCalculator.Current(days, Rules(TrackingMode.Lenient, Day(7), first: DayOfWeek.Sunday)).Should().Be(1, "one week, one grace");
    }

    [TestMethod]
    public void Current_WeekAcrossNewYear_HasOneGrace()
    {
        // Mon Dec 28 2026 to Sun Jan 3 2027: misses on Dec 30 and Jan 2.
        DateOnly start = new(2026, 12, 28);
        var days = Days("xx.xx.x", start);

        StreakCalculator.Current(days, Rules(TrackingMode.Lenient, start.AddDays(6))).Should().Be(1);
    }

    [TestMethod]
    public void Current_MissesEitherSideOfNewYearsWeek_AreGracedSeparately()
    {
        // Sun Jan 3 2027 ends one Monday week, Mon Jan 4 starts the next.
        DateOnly start = new(2026, 12, 31);
        var days = Days("xxx..x", start);

        StreakCalculator.Current(days, Rules(TrackingMode.Lenient, start.AddDays(5))).Should().Be(4);
    }

    [TestMethod]
    [DataRow("2027-03-22", "xxxxx.." + "x", 1)]   // Sat Mar 27 and Sun Mar 28 (clocks go forward): one week
    [DataRow("2027-03-22", "xxxxxx." + ".x", 7)]  // Sun Mar 28 and Mon Mar 29: two weeks
    [DataRow("2027-10-25", "xxxxxx." + ".x", 7)]  // Sun Oct 31 (clocks go back) and Mon Nov 1: two weeks
    public void Current_DaylightSavingWeeks_KeepSevenDays(string monday, string pattern, int expected)
    {
        var start = DateOnly.Parse(monday, System.Globalization.CultureInfo.InvariantCulture);

        StreakCalculator.Current(Days(pattern, start), Rules(TrackingMode.Lenient, start.AddDays(pattern.Length - 1))).Should().Be(expected);
    }

    [TestMethod]
    public void Streaks_LenientThenStrict_MissAfterTheSwitchBreaks()
    {
        // Misses on Dec 2 (week 1) and Dec 9 (week 2); strict from Monday Dec 7.
        var days = Days("x.xxxxxx.x");
        var modes = new ModeTimeline(TrackingMode.Lenient, []).SwitchTo(TrackingMode.Strict, Day(6), _start);

        var streaks = StreakCalculator.Of(days, new TrackingRules(modes, Day(9).ToDateTime(new TimeOnly(18, 0)), DayOfWeek.Monday));

        StreakCalculator.Current(days, Lenient(9)).Should().Be(8, "both misses would be graced while lenient");
        streaks.Current.Should().Be(1);
        streaks.Longest.Should().Be(7, "the lenient miss before the switch stays graced");
    }

    [TestMethod]
    public void Streaks_StrictThenLenient_MissBeforeTheSwitchStillBroke()
    {
        var days = Days("x.xxxxxx.x");
        var modes = new ModeTimeline(TrackingMode.Strict, []).SwitchTo(TrackingMode.Lenient, Day(6), _start);

        var streaks = StreakCalculator.Of(days, new TrackingRules(modes, Day(9).ToDateTime(new TimeOnly(18, 0)), DayOfWeek.Monday));

        streaks.Current.Should().Be(7, "the strict miss broke the run; the lenient one after the switch is graced");
        streaks.Longest.Should().Be(7);
    }
}
