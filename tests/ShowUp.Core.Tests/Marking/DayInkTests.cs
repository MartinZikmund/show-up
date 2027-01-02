using AwesomeAssertions;
using ShowUp.Core.Catalog;
using ShowUp.Core.Marking;

namespace ShowUp.Core.Tests.Marking;

[TestClass]
public sealed class DayInkTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void For_Auto_FillsTheDayWithTheProgramColour(bool isDark)
    {
        var palette = ProgramPalette.For("#FFD400");

        DayInk.For(MarkerColor.Auto, "#FFD400", isDark).Should().Be(new DayInk(palette.Base, palette.Text, palette.Text));
    }

    [TestMethod]
    public void For_ChosenColour_KeepsTheCardAndUsesTheInk()
    {
        var (light, dark) = MarkerPalette.Resolve(MarkerColor.Blue);

        DayInk.For(MarkerColor.Blue, "#FFD400", false).Should().Be(new DayInk(null, light, null));
        DayInk.For(MarkerColor.Blue, "#FFD400", true).Should().Be(new DayInk(null, dark, null));
    }

    [TestMethod]
    [DataRow("#FFD400")]
    [DataRow("#C8102E")]
    [DataRow("")]
    [DataRow(null)]
    public void For_Auto_InkIsReadable(string? accent)
    {
        var ink = DayInk.For(MarkerColor.Auto, accent, false);

        ColorContrast.Ratio(ink.Ink, ink.Fill!.Value).Should().BeGreaterThanOrEqualTo(4.5);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Paused_IsGreyAndReadable(bool isDark)
    {
        var ink = DayInk.Paused(isDark);

        var fill = ink.Fill!.Value;
        fill.R.Should().Be(fill.G).And.Be(fill.B);
        ColorContrast.Ratio(ink.Text!.Value, fill).Should().BeGreaterThanOrEqualTo(4.5);
        ColorContrast.Ratio(ink.Ink, fill).Should().BeGreaterThanOrEqualTo(4.5);
    }
}
