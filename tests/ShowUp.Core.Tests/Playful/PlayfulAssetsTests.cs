using System.Text.Json;
using AwesomeAssertions;
using ShowUp.Core.Playful;
using ShowUp.Core.Tests.Packaging;

namespace ShowUp.Core.Tests.Playful;

[TestClass]
public class PlayfulAssetsTests
{
    public static IEnumerable<object[]> Assets => Enum.GetValues<PlayfulAsset>().Select(a => new object[] { a });

    [TestMethod]
    [DynamicData(nameof(Assets))]
    public void FileName_EveryAsset_ExistsInTheAnimationsFolder(PlayfulAsset asset) =>
        File.Exists(PathOf(asset)).Should().BeTrue();

    [TestMethod]
    [DynamicData(nameof(Assets))]
    public void Uri_EveryAsset_PointsIntoTheAppPackage(PlayfulAsset asset) =>
        PlayfulAssets.Uri(asset).ToString().Should().Be($"ms-appx:///Assets/Animations/{PlayfulAssets.FileName(asset)}");

    [TestMethod]
    [DynamicData(nameof(Assets))]
    public void RestProgress_EveryAsset_MatchesTheRestMarker(PlayfulAsset asset)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(PathOf(asset)));
        var root = json.RootElement;
        double inPoint = root.GetProperty("ip").GetDouble();
        double outPoint = root.GetProperty("op").GetDouble();
        double rest = root.GetProperty("markers").EnumerateArray()
            .Single(m => m.GetProperty("cm").GetString() == "rest").GetProperty("tm").GetDouble();

        PlayfulAssets.RestProgress(asset).Should().BeApproximately((rest - inPoint) / (outPoint - inPoint), 1e-9);
    }

    [TestMethod]
    public void AnimationsFolder_HoldsOnlyKnownAssets()
    {
        var onDisk = Directory.GetFiles(Folder, "*.json").Select(Path.GetFileName);

        onDisk.Should().BeEquivalentTo(Enum.GetValues<PlayfulAsset>().Select(PlayfulAssets.FileName));
    }

    [TestMethod]
    [DynamicData(nameof(Assets))]
    public void StillUri_EveryAsset_HasAStillImage(PlayfulAsset asset)
    {
        var uri = PlayfulAssets.StillUri(asset).ToString();

        // The resizetizer turns stills/x.svg into x.png (plus scale variants) in every head's output.
        uri.Should().StartWith("ms-appx:///Assets/Animations/stills/").And.EndWith(".png");
        File.Exists(Path.Combine(Folder, "stills", Path.ChangeExtension(Path.GetFileName(uri), ".svg"))).Should().BeTrue();
    }

    [TestMethod]
    public void StillsFolder_HoldsOnlyKnownImages()
    {
        var onDisk = Directory.GetFiles(Path.Combine(Folder, "stills"), "*.svg").Select(Path.GetFileName);

        onDisk.Should().BeEquivalentTo(Enum.GetValues<PlayfulAsset>().Select(a => Path.ChangeExtension(Path.GetFileName(PlayfulAssets.StillUri(a).ToString()), ".svg")));
    }

    // Android rewrites asset names with anything but lowercase letters, digits and underscores.
    [TestMethod]
    [DynamicData(nameof(Assets))]
    public void FileName_EveryAsset_IsAndroidSafe(PlayfulAsset asset) =>
        PlayfulAssets.FileName(asset).Should().MatchRegex("^[a-z0-9_]+\\.json$");

    internal static string Folder => Path.Combine(RepoPaths.Root, "src", "ShowUp", "Assets", "Animations");

    private static string PathOf(PlayfulAsset asset) => Path.Combine(Folder, PlayfulAssets.FileName(asset));
}
