using AwesomeAssertions;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Tracking;

[TestClass]
public class ScheduleShiftTests
{
    [TestMethod]
    [DataRow(1d, 1)]
    [DataRow(30d, 30)]
    [DataRow(7d, 7)]
    public void DaysFrom_WholeDaysInRange_ReturnsThem(double value, int expected)
    {
        ScheduleShift.DaysFrom(value).Should().Be(expected);
    }

    [TestMethod]
    [DataRow(2.5)]
    [DataRow(3.5)]
    [DataRow(0.999)]
    [DataRow(0d)]
    [DataRow(31d)]
    [DataRow(-1d)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void DaysFrom_FractionsAndOutOfRange_AreRefused(double value)
    {
        ScheduleShift.DaysFrom(value).Should().BeNull();
    }

    [TestMethod]
    [DataRow(2.5, 3d)]
    [DataRow(3.5, 4d)]
    [DataRow(2.4, 2d)]
    [DataRow(7d, 7d)]
    [DataRow(0.4, 1d)]
    [DataRow(-3d, 1d)]
    [DataRow(30.5, 30d)]
    [DataRow(45.6, 30d)]
    public void Coerce_RoundsHalfAwayFromZeroAndClamps(double value, double expected)
    {
        ScheduleShift.Coerce(value).Should().Be(expected);
    }

    [TestMethod]
    public void Coerce_Cleared_StaysCleared()
    {
        double.IsNaN(ScheduleShift.Coerce(double.NaN)).Should().BeTrue();
    }

    [TestMethod]
    [DataRow(2.5)]
    [DataRow(0.1)]
    [DataRow(99d)]
    [DataRow(double.PositiveInfinity)]
    public void Coerce_AnyNumber_IsThenAccepted(double value)
    {
        ScheduleShift.DaysFrom(ScheduleShift.Coerce(value)).Should().NotBeNull("what the box shows is what Shift uses");
    }
}
