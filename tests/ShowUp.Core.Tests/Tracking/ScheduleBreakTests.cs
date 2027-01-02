using AwesomeAssertions;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Tracking;

[TestClass]
public sealed class ScheduleBreakTests
{
    private static readonly DateOnly _start = new(2026, 11, 16);

    private static EnrollmentCalendar Calendar(DateOnly today, IReadOnlyList<ScheduleShift> shifts, params ScheduleBreak[] breaks) =>
        new(_start, 10, shifts, breaks, today);

    [TestMethod]
    public void Calendar_ClosedBreak_MovesItsDaysBehindIt()
    {
        var calendar = Calendar(_start.AddDays(5), [], new ScheduleBreak(_start.AddDays(2), _start.AddDays(4)));

        calendar.DateOf(1).Should().Be(_start.AddDays(1));
        calendar.DateOf(2).Should().Be(_start.AddDays(5));
        calendar.DayIndexOn(_start.AddDays(3)).Should().BeNull();
    }

    [TestMethod]
    public void Calendar_OpenBreak_GrowsEveryDay()
    {
        ScheduleBreak open = new(_start.AddDays(2), null);

        Calendar(_start.AddDays(2), [], open).DateOf(2).Should().Be(_start.AddDays(3));
        Calendar(_start.AddDays(8), [], open).DateOf(2).Should().Be(_start.AddDays(9));
    }

    [TestMethod]
    public void Calendar_OpenBreakFromTomorrow_MovesNothingYet()
    {
        Calendar(_start.AddDays(1), [], new ScheduleBreak(_start.AddDays(2), null)).DateOf(2).Should().Be(_start.AddDays(2));
    }

    [TestMethod]
    public void Calendar_ShiftBeforeAndAfterABreak_AppliesThemInOrder()
    {
        // Shifted by 1 from day 2, then two days of break, then shifted by 1 from the day it went on.
        var calendar = Calendar(
            _start.AddDays(5),
            [new(_start.AddDays(2), 1), new(_start.AddDays(5), 1)],
            new ScheduleBreak(_start.AddDays(3), _start.AddDays(4), AfterShifts: 1));

        calendar.DateOf(1).Should().Be(_start.AddDays(1));
        calendar.DateOf(2).Should().Be(_start.AddDays(6));
    }

    [TestMethod]
    public void WithoutLatestShift_BreakTakenSince_IsNull()
    {
        ScheduleShift shift = new(_start, 1);
        ScheduleBreak after = new(_start.AddDays(3), _start.AddDays(4), AfterShifts: 1);
        ScheduleBreak before = after with { AfterShifts = 0 };

        Calendar(_start.AddDays(5), [shift], after).WithoutLatestShift().Should().BeNull();
        Calendar(_start.AddDays(5), [shift], before).WithoutLatestShift()!.Breaks.Should().Equal(before);
    }

    [TestMethod]
    [DataRow(null, 2)]
    [DataRow(4, 0)]
    public void Parse_Formatted_IsTheSame(int? until, int afterShifts)
    {
        ScheduleBreak value = new(_start, until is { } days ? _start.AddDays(days) : null, afterShifts);

        ScheduleBreak.Parse(value.From.DayNumber.ToString(), value.Format()).Should().Be(value);
    }

    [TestMethod]
    [DataRow("removed")]
    [DataRow("")]
    [DataRow("x;0")]
    [DataRow("1;0")]
    [DataRow("9999999;0")]
    public void Parse_RemovedOrUnreadable_IsNull(string value) => ScheduleBreak.Parse(_start.DayNumber.ToString(), value).Should().BeNull();

    [TestMethod]
    public void Merge_OverlappingFromTwoDevices_KeepsTheEarlierOne()
    {
        ScheduleBreak first = new(_start, _start.AddDays(3));
        ScheduleBreak overlapping = new(_start.AddDays(2), null);
        ScheduleBreak later = new(_start.AddDays(5), null);

        ScheduleBreak.Merge([later, overlapping, first]).Should().Equal(first, later);
    }
}
