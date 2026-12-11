using System.Globalization;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Achievements;
using ShowUp.Core.Tests.Achievements;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class AchievementsViewModelTests
{
    private readonly FakeAchievementService _achievements = new();
    private readonly RecordingNavigationService _navigation = new();

    private AchievementsViewModel Create() =>
        new(_achievements, _navigation, new WeakReferenceMessenger(), new FakeStringLocalizer(), new FakeTimeProvider(), NullLogger<AchievementsViewModel>.Instance);

    [TestMethod]
    public async Task Load_ShowsEveryBadge_EarnedFullyAndLockedDimmed()
    {
        _achievements.States.Add(new(AchievementCatalog.Get(AchievementId.FirstCross), new DateOnly(2026, 11, 3)));
        _achievements.States.Add(new(AchievementCatalog.Get(AchievementId.Streak7), null));
        var viewModel = Create();

        await viewModel.LoadAsync();

        var (earned, locked) = (viewModel.Items[0], viewModel.Items[1]);
        earned.IsEarned.Should().BeTrue();
        earned.Opacity.Should().Be(1);
        locked.IsEarned.Should().BeFalse();
        locked.Opacity.Should().BeLessThan(1);
        locked.StatusText.Should().Be("AchievementLocked");
        viewModel.SummaryText.Should().Be("AchievementsSummary(1,2)");
    }

    [TestMethod]
    public async Task Load_EarnedBadge_StatusCarriesTheDate()
    {
        _achievements.States.Add(new(AchievementCatalog.Get(AchievementId.FirstCross), new DateOnly(2026, 11, 3)));
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Items.Single().StatusText.Should().Be($"AchievementEarnedOn({new DateOnly(2026, 11, 3).ToString("d", CultureInfo.CurrentCulture)})");
    }

    [TestMethod]
    public async Task Load_EveryBadgeHasAnAccessibleNameNamingTitleStateAndHowToEarnIt()
    {
        _achievements.States.Add(new(AchievementCatalog.Get(AchievementId.Streak7), null));
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Items.Single().AutomationName.Should().Be("AchievementAutomationName(Achievement_Streak7_Title,AchievementLocked,Achievement_Streak7_Description)");
    }

    [TestMethod]
    public void GoBack_GoesBack()
    {
        Create().GoBackCommand.Execute(null);

        _navigation.BackCount.Should().Be(1);
    }
}
