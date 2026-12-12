using System.Xml.Linq;
using AwesomeAssertions;

namespace ShowUp.Core.Tests.Packaging;

/// <summary>
/// Lottie-Windows depends on Win2D 1.0.5.1, which ships its native DLL only under win10-* RIDs. The portable RID graph
/// doesn't map win-x64 to those, so a RID-specific build or publish ships no Microsoft.Graphics.Canvas.dll and every
/// animation silently renders nothing. Win2D 1.3.1+ uses win-* RIDs.
/// </summary>
[TestClass]
public class Win2DPackageTests
{
    [TestMethod]
    public void Win2D_IsPinnedToAVersionWithPortableRids()
    {
        var props = XDocument.Load(Path.Combine(RepoPaths.Root, "src", "Directory.Packages.props"));
        var version = props.Descendants("PackageVersion")
            .SingleOrDefault(e => (string?)e.Attribute("Include") == "Microsoft.Graphics.Win2D")?.Attribute("Version")?.Value;

        version.Should().NotBeNull();
        Version.Parse(version!).Should().BeGreaterThanOrEqualTo(new Version(1, 3, 1));
    }

    [TestMethod]
    public void WindowsHead_ReferencesWin2DNextToLottie()
    {
        var project = XDocument.Load(Path.Combine(RepoPaths.Root, "src", "ShowUp", "ShowUp.csproj"));
        var lottieGroup = project.Descendants("PackageReference")
            .Single(e => (string?)e.Attribute("Include") == "CommunityToolkit.WinUI.Lottie").Parent!;

        lottieGroup.Elements("PackageReference").Select(e => (string?)e.Attribute("Include"))
            .Should().Contain("Microsoft.Graphics.Win2D");
    }
}
