using System.Security.Cryptography;
using AwesomeAssertions;
using ShowUp.Core.Catalog;
using ShowUp.Core.Playful;

namespace ShowUp.Core.Tests.Packaging;

/// <summary>Every bundled third-party asset must be attributed before it ships.</summary>
[TestClass]
public class ThirdPartyNoticesTests
{
    private static string Notices => File.ReadAllText(Path.Combine(RepoPaths.Root, "THIRD-PARTY-NOTICES.md"));

    public static IEnumerable<object[]> AnimationFiles =>
        Directory.GetFiles(AnimationsFolder, "*", SearchOption.AllDirectories)
            .Where(f => !Path.GetFileName(f).StartsWith("LICENSE", StringComparison.OrdinalIgnoreCase))
            .Select(f => new object[] { Path.GetRelativePath(AnimationsFolder, f).Replace('\\', '/') });

    private static string AnimationsFolder => Path.Combine(RepoPaths.Root, "src", "ShowUp", "Assets", "Animations");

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
    public void StillsFolder_CarriesTheApacheLicense() =>
        File.ReadAllText(Path.Combine(AnimationsFolder, "stills", "LICENSE")).Should().Contain("Apache License");

    [TestMethod]
    public void Fonts_EachBundledFile_IsInTheNotices()
    {
        var fonts = Path.Combine(RepoPaths.Root, "src", "ShowUp", "Assets", "Fonts");
        foreach (var font in Directory.GetFiles(fonts, "*.ttf"))
        {
            Notices.Should().Contain(Path.GetFileName(font));
        }

        File.ReadAllText(Path.Combine(fonts, "OFL.txt")).Should().Contain("Sofia Sans");
    }

    [TestMethod]
    public void Photos_EachOne_IsCreditedWithItsPhotographerSourceAndChecksum()
    {
        Credits.Photos.Select(p => p.PhotoKey).Should().BeEquivalentTo(ProgramPhotos.Keys);

        foreach (var photo in Credits.Photos)
        {
            var bytes = File.ReadAllBytes(Path.Combine(RepoPaths.Root, "src", "ShowUp", ProgramPhotos.PathOf(photo.PhotoKey)));
            var row = Notices.Split('\n').SingleOrDefault(l => l.StartsWith($"| `src/ShowUp/{ProgramPhotos.PathOf(photo.PhotoKey)}` |", StringComparison.Ordinal));

            row.Should().NotBeNull(photo.PhotoKey).And.Contain($"[{photo.Author}](").And.Contain(photo.Source.ToString())
                .And.Contain(Convert.ToHexStringLower(SHA256.HashData(bytes)), "the credit belongs to exactly this file");
        }

        Notices.Should().Contain(Credits.PhotoLicense.ToString());
    }

    [TestMethod]
    public void Credits_LinkEverySourceTheNoticesName()
    {
        foreach (var credit in Credits.All)
        {
            Notices.Should().Contain(credit.Source.ToString(), $"{credit.Name} is credited in the app");
        }
    }
}
