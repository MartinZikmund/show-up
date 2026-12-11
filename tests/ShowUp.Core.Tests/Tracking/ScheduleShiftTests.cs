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
}
