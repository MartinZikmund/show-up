using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using ShowUp.Core.Marking;
using ShowUp.Core.Messages;
using ShowUp.Core.Tests.Entitlements;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class PenPickerViewModelTests
{
    private readonly FakeAppPreferences _preferences = new();
    private readonly WeakReferenceMessenger _messenger = new();
    private readonly FakeEntitlementService _entitlements = new() { IsPro = true };

    private PenPickerViewModel Create()
    {
        PenPickerViewModel viewModel = new(new FakeStringLocalizer(), _preferences, _messenger, _entitlements);
        viewModel.Refresh();
        return viewModel;
    }

    [TestMethod]
    public void Refresh_ShowsTheStoredColorAndThickness()
    {
        _preferences.MarkerColor = MarkerColor.Blue;
        _preferences.PenThickness = PenThickness.Thin;

        var viewModel = Create();

        viewModel.SelectedMarkerSwatch!.Color.Should().Be(MarkerColor.Blue);
        viewModel.SelectedThickness!.Thickness.Should().Be(PenThickness.Thin);
        viewModel.Thicknesses.Where(t => t.IsSelected).Select(t => t.Thickness).Should().Equal(PenThickness.Thin);
    }

    [TestMethod]
    public void MarkerSwatches_AreAutoPlusSixInOrder()
    {
        var viewModel = Create();

        viewModel.MarkerSwatches.Select(s => s.AutomationId).Should().Equal(
            "MarkerColor_Auto", "MarkerColor_Red", "MarkerColor_Blue", "MarkerColor_Green", "MarkerColor_Purple", "MarkerColor_Orange", "MarkerColor_Contrast");
    }

    [TestMethod]
    public void SelectedMarkerSwatch_Set_ChangesTheGlobalColorAndRepaints()
    {
        var viewModel = Create();
        List<MarkerColor> painted = [];
        _messenger.Register<MarkerColorChangedMessage>(this, (_, m) => painted.Add(m.Color));

        viewModel.SelectedMarkerSwatch = viewModel.MarkerSwatches.First(s => s.Color == MarkerColor.Green);

        _preferences.MarkerColor.Should().Be(MarkerColor.Green);
        painted.Should().Equal(MarkerColor.Green);
        viewModel.MarkerSwatches.Where(s => s.IsSelected).Select(s => s.Color).Should().Equal(MarkerColor.Green);
    }

    [TestMethod]
    public void SelectedMarkerSwatch_NotPro_IsIgnoredAndShowsAuto()
    {
        _entitlements.IsPro = false;
        _preferences.MarkerColor = MarkerColor.Purple;
        var viewModel = Create();

        viewModel.SelectedMarkerSwatch = viewModel.MarkerSwatches.First(s => s.Color == MarkerColor.Orange);

        viewModel.CanChangeMarkerColor.Should().BeFalse();
        viewModel.IsMarkerColorLocked.Should().BeTrue();
        viewModel.SelectedMarkerSwatch!.Color.Should().Be(MarkerColor.Auto);
        _preferences.MarkerColor.Should().Be(MarkerColor.Purple);
    }

    [TestMethod]
    public void ColorHelpText_ExplainsWhyTheRowIsDisabledOnlyWhenLocked()
    {
        _entitlements.IsPro = false;
        Create().ColorHelpText.Should().Be("PenColorLockedHelp");

        _entitlements.IsPro = true;
        Create().ColorHelpText.Should().BeEmpty();
    }

    [TestMethod]
    public void SelectedThickness_Set_ChangesTheSettingAndTellsTheApp()
    {
        var viewModel = Create();
        List<PenThickness> received = [];
        _messenger.Register<PenThicknessChangedMessage>(this, (_, m) => received.Add(m.Thickness));

        viewModel.SelectedThickness = viewModel.Thicknesses.First(t => t.Thickness == PenThickness.Thick);

        _preferences.PenThickness.Should().Be(PenThickness.Thick);
        received.Should().Equal(PenThickness.Thick);
    }

    [TestMethod]
    public void SelectedThickness_NotPro_StillChanges()
    {
        _entitlements.IsPro = false;
        var viewModel = Create();

        viewModel.SelectedThickness = viewModel.Thicknesses.First(t => t.Thickness == PenThickness.Thin);

        _preferences.PenThickness.Should().Be(PenThickness.Thin);
    }

    [TestMethod]
    public void Refresh_DoesNotWrite()
    {
        _preferences.MarkerColor = MarkerColor.Red;
        List<object> sent = [];
        _messenger.Register<MarkerColorChangedMessage>(this, (_, m) => sent.Add(m));
        _messenger.Register<PenThicknessChangedMessage>(this, (_, m) => sent.Add(m));

        Create();

        sent.Should().BeEmpty();
    }
}
