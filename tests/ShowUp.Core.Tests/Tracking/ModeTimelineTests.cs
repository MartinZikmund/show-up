using AwesomeAssertions;
using ShowUp.Core.Storage;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Tracking;

[TestClass]
public class ModeTimelineTests
{
    private static readonly DateOnly _start = new(2026, 12, 1);

    [TestMethod]
    public void On_NoHistory_CurrentModeEverywhere()
    {
        ModeTimeline modes = new(TrackingMode.Strict, []);

        modes.On(_start).Should().Be(TrackingMode.Strict);
        modes.On(_start.AddDays(40)).Should().Be(TrackingMode.Strict);
    }

    [TestMethod]
    public void SwitchTo_OtherMode_AppliesFromThatDayAndEarlierDaysKeepTheOld()
    {
        var switched = new ModeTimeline(TrackingMode.Lenient, []).SwitchTo(TrackingMode.Strict, _start.AddDays(10), _start);

        switched.Current.Should().Be(TrackingMode.Strict);
        switched.On(_start.AddDays(9)).Should().Be(TrackingMode.Lenient);
        switched.On(_start.AddDays(10)).Should().Be(TrackingMode.Strict);
        switched.CurrentSince.Should().Be(_start.AddDays(10));
    }

    [TestMethod]
    public void SwitchTo_SameMode_ChangesNothing()
    {
        ModeTimeline modes = new(TrackingMode.Lenient, []);

        modes.SwitchTo(TrackingMode.Lenient, _start.AddDays(3), _start).Should().BeSameAs(modes);
    }

    [TestMethod]
    public void SwitchTo_BackAndForthOnOneDay_LeavesNoHistory()
    {
        var day = _start.AddDays(5);

        var back = new ModeTimeline(TrackingMode.Lenient, [])
            .SwitchTo(TrackingMode.Strict, day, _start)
            .SwitchTo(TrackingMode.Lenient, day, _start);

        back.Current.Should().Be(TrackingMode.Lenient);
        back.Earlier.Should().BeEmpty();
    }

    [TestMethod]
    public void SwitchTo_ThreeTimes_EveryPeriodKeepsItsMode()
    {
        var modes = new ModeTimeline(TrackingMode.Lenient, [])
            .SwitchTo(TrackingMode.Strict, _start.AddDays(10), _start)
            .SwitchTo(TrackingMode.Lenient, _start.AddDays(20), _start)
            .SwitchTo(TrackingMode.Strict, _start.AddDays(30), _start);

        modes.On(_start).Should().Be(TrackingMode.Lenient);
        modes.On(_start.AddDays(15)).Should().Be(TrackingMode.Strict);
        modes.On(_start.AddDays(25)).Should().Be(TrackingMode.Lenient);
        modes.On(_start.AddDays(35)).Should().Be(TrackingMode.Strict);
    }

    [TestMethod]
    public void SwitchTo_OnOrBeforeStart_ReplacesTheModeOutright()
    {
        var modes = new ModeTimeline(TrackingMode.Lenient, []).SwitchTo(TrackingMode.Strict, _start.AddDays(-3), _start);

        modes.Should().BeEquivalentTo(new ModeTimeline(TrackingMode.Strict, []));
    }

    [TestMethod]
    public void Starting_StrictWithPastStart_DaysBeforeTodayAreLenient()
    {
        var today = _start.AddDays(7);

        var modes = ModeTimeline.Starting(TrackingMode.Strict, _start, today);

        modes.Current.Should().Be(TrackingMode.Strict);
        modes.On(today.AddDays(-1)).Should().Be(TrackingMode.Lenient);
        modes.On(today).Should().Be(TrackingMode.Strict);
    }

    [TestMethod]
    [DataRow(TrackingMode.Strict, 0)]
    [DataRow(TrackingMode.Strict, 3)]
    [DataRow(TrackingMode.Lenient, -5)]
    public void Starting_TodayFutureOrLenient_OneModeThroughout(TrackingMode mode, int startOffset)
    {
        var modes = ModeTimeline.Starting(mode, _start.AddDays(startOffset), _start);

        modes.Should().BeEquivalentTo(new ModeTimeline(mode, []));
    }

    [TestMethod]
    public void Format_ThenParse_RoundTrips()
    {
        var modes = new ModeTimeline(TrackingMode.Lenient, [])
            .SwitchTo(TrackingMode.Strict, _start.AddDays(10), _start)
            .SwitchTo(TrackingMode.Lenient, _start.AddDays(20), _start);

        var parsed = ModeTimeline.Parse(modes.Current, modes.FormatHistory());

        parsed.Should().BeEquivalentTo(modes);
    }

    [TestMethod]
    public void Parse_UnreadableEntries_AreSkipped()
    {
        var until = _start.AddDays(4);

        var modes = ModeTimeline.Parse(TrackingMode.Strict, $"nonsense;{until.DayNumber}:0;12:7;:");

        modes.Earlier.Should().Equal(new ModePeriod(TrackingMode.Lenient, until));
    }

    [TestMethod]
    public void Of_Enrollment_ReadsModeAndHistory()
    {
        EnrollmentEntity enrollment = new() { Mode = TrackingMode.Strict, ModeHistory = $"{_start.AddDays(2).DayNumber}:0" };

        var modes = ModeTimeline.Of(enrollment);

        modes.On(_start).Should().Be(TrackingMode.Lenient);
        modes.On(_start.AddDays(2)).Should().Be(TrackingMode.Strict);
    }
}
