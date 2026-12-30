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
    public void Deep_Grey_StaysGrey()
    {
        var deep = ProgramPalette.For("#A0A0A0").Deep;

        deep.R.Should().Be(deep.G).And.Be(deep.B);
    }

    [TestMethod]
    [DataRow("#FFD400")]
    [DataRow("#C8102E")]
    [DataRow("#000000")]
    [DataRow("")]
    public void Deep_AnyAccent_KeepsWhiteTextReadable(string accent) =>
        ColorContrast.Ratio(Colors.White, ProgramPalette.For(accent).Deep).Should().BeGreaterThanOrEqualTo(4.5);

    [TestMethod]
    public void Deep_AccentThatAlreadyWorks_StaysAsItIs() =>
        ProgramPalette.For("#C8102E").Deep.Should().Be(ProgramPalette.Parse("#C8102E"));

    [TestMethod]
    public void EveryCatalogProgram_HasReadableTextOnItsDaysAndCovers()
    {
        foreach (var program in CatalogFolderTests.LoadCatalog(CatalogFolderTests.FindCatalogDir()).Programs)
        {
            var palette = ProgramPalette.For(program.AccentColor);

            ColorContrast.Ratio(palette.Text, palette.Base).Should().BeGreaterThanOrEqualTo(4.5, program.Id);
            ColorContrast.Ratio(Colors.White, palette.Deep).Should().BeGreaterThanOrEqualTo(4.5, program.Id);
        }
    }
}
