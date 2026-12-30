using AwesomeAssertions;
using Microsoft.UI;
using ShowUp.Core.Catalog;
using ShowUp.Core.Marking;
using Windows.UI;

namespace ShowUp.Core.Tests.Catalog;

[TestClass]
public sealed class ProgramPaletteTests
{
    [TestMethod]
    [DataRow("#005EB8", true)]
    [DataRow("#C6E000", false)]
    [DataRow("#6B3FA0", true)]
    [DataRow("#8C9299", false)]
    public void For_PicksTheReadableTextColor(string accent, bool white) =>
        ProgramPalette.For(accent).Text.Should().Be(white ? Colors.White : Colors.Black);

    [TestMethod]
    public void For_NotAColor_FallsBackToSlate() =>
        ProgramPalette.For("nope").Base.Should().Be(Color.FromArgb(255, 0x44, 0x4B, 0x52));

    [TestMethod]
    public void For_Grey_StaysGrey()
    {
        var glow = ProgramPalette.For("#808080").Glow;

        glow.R.Should().Be(glow.G).And.Be(glow.B);
    }

    // The gradient moves away from the text colour, so the text is never harder to read than on the flat accent.
    [TestMethod]
    public void EveryCatalogProgram_HasReadableTextAcrossTheGradient()
    {
        foreach (var program in CatalogFolderTests.LoadCatalog(CatalogFolderTests.FindCatalogDir()).Programs)
        {
            var palette = ProgramPalette.For(program.AccentColor);
            double flat = ColorContrast.Ratio(palette.Text, palette.Base);

            flat.Should().BeGreaterThanOrEqualTo(4.5, program.Id);
            ColorContrast.Ratio(palette.Text, palette.Glow).Should().BeGreaterThan(flat, program.Id);
        }
    }
}
