using AwesomeAssertions;
using ShowUp.Core.Playful;

namespace ShowUp.Core.Tests.Packaging;

/// <summary>Every bundled third-party asset must be attributed before it ships.</summary>
[TestClass]
public class ThirdPartyNoticesTests
{
    private static string Notices => File.ReadAllText(Path.Combine(RepoPaths.Root, "THIRD-PARTY-NOTICES.md"));

    public static IEnumerable<object[]> AnimationFiles =>
        Directory.GetFiles(Path.Combine(RepoPaths.Root, "src", "ShowUp", "Assets", "Animations"))
            .Where(f => !Path.GetFileName(f).Equals("LICENSE.md", StringComparison.OrdinalIgnoreCase))
            .Select(f => new object[] { Path.GetFileName(f) });

    [TestMethod]
    [DynamicData(nameof(AnimationFiles))]
    public void Notices_ListEveryAnimationFile(string file) =>
        Notices.Should().Contain($"src/ShowUp/Assets/Animations/{file}");

    [TestMethod]
    public void Notices_LinkTheCcBy4License() =>
        Notices.Should().Contain("https://creativecommons.org/licenses/by/4.0/");

    [TestMethod]
    public void AnimationsFolder_CarriesItsLicenseFile() =>
        File.Exists(Path.Combine(RepoPaths.Root, "src", "ShowUp", "Assets", "Animations", "LICENSE.md")).Should().BeTrue();

    [TestMethod]
    public void Credits_LinkEverySourceTheNoticesName()
    {
        foreach (var credit in Credits.All)
        {
            Notices.Should().Contain(credit.Source.ToString(), $"{credit.Name} is credited in the app");
        }
    }
}
