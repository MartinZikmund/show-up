using AwesomeAssertions;
using ShowUp.Core.Playful;
using ShowUp.Core.Tests.Entitlements;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public class CreditsViewModelTests
{
    [TestMethod]
    public void Items_ListEveryCredit()
    {
        CreditsViewModel viewModel = new(new FakeStringLocalizer(), new RecordingLauncher());

        viewModel.Items.Select(i => i.Name).Should().Equal(
            [.. Credits.All.Select(c => c.Name), .. Credits.Photos.Select(p => $"Photo_{p.PhotoKey}")]);
    }

    [TestMethod]
    public void Items_NotoEmoji_IsAttributedToGoogleUnderCcBy()
    {
        CreditsViewModel viewModel = new(new FakeStringLocalizer(), new RecordingLauncher());

        var noto = viewModel.Items.Single(i => i.Name == "Animated Noto Emoji");

        noto.Attribution.Should().Contain("Google").And.Contain("CC BY 4.0");
    }

    [TestMethod]
    public async Task Items_Photo_NamesThePhotographerAndOpensTheOriginal()
    {
        RecordingLauncher launcher = new();
        CreditsViewModel viewModel = new(new FakeStringLocalizer(), launcher);
        var ropes = viewModel.Items.Single(i => i.Name == "Photo_ropes");

        await ropes.OpenSourceCommand.ExecuteAsync(null);

        ropes.Attribution.Should().Be("Scott Webb · CC0 1.0");
        launcher.Launched.Should().Equal(new Uri("https://stocksnap.io/photo/girl-woman-MRTPJW5I7U"));
    }

    [TestMethod]
    public async Task OpenSource_LaunchesTheSourcePage()
    {
        RecordingLauncher launcher = new();
        CreditsViewModel viewModel = new(new FakeStringLocalizer(), launcher);
        var item = viewModel.Items[0];

        await item.OpenSourceCommand.ExecuteAsync(null);

        launcher.Launched.Should().Equal(Credits.All[0].Source);
    }

    [TestMethod]
    public async Task OpenLicense_LaunchesTheLicensePage()
    {
        RecordingLauncher launcher = new();
        CreditsViewModel viewModel = new(new FakeStringLocalizer(), launcher);
        var item = viewModel.Items[0];

        await item.OpenLicenseCommand.ExecuteAsync(null);

        launcher.Launched.Should().Equal(Credits.All[0].License);
    }
}
