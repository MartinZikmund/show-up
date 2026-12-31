using AwesomeAssertions;
using ShowUp.Core.Catalog;

namespace ShowUp.Core.Tests.Catalog;

[TestClass]
public sealed class ProgramBandsTests
{
    [TestMethod]
    [DataRow(1, LengthBand.UpTo20)]
    [DataRow(20, LengthBand.UpTo20)]
    [DataRow(21, LengthBand.From21To30)]
    [DataRow(30, LengthBand.From21To30)]
    [DataRow(31, LengthBand.From31To45)]
    [DataRow(45, LengthBand.From31To45)]
    [DataRow(46, LengthBand.Over45)]
    public void Length_Minutes_FallIntoTheirBand(int minutes, LengthBand expected) =>
        ProgramBands.Length(minutes).Should().Be(expected);

    [TestMethod]
    [DataRow(7, DurationBand.UpTo4Weeks)]
    [DataRow(28, DurationBand.UpTo4Weeks)]
    [DataRow(29, DurationBand.From5To8Weeks)]
    [DataRow(56, DurationBand.From5To8Weeks)]
    [DataRow(57, DurationBand.From9To12Weeks)]
    [DataRow(84, DurationBand.From9To12Weeks)]
    [DataRow(85, DurationBand.Over12Weeks)]
    public void Duration_Days_FallIntoTheirBand(int days, DurationBand expected) =>
        ProgramBands.Duration(days).Should().Be(expected);
}
