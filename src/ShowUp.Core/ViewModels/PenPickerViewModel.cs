using CommunityToolkit.Mvvm.Messaging;
using ShowUp.Core.Entitlements;
using ShowUp.Core.Marking;
using ShowUp.Core.Messages;
using ShowUp.Services.Settings;

namespace ShowUp.Core.ViewModels;

/// <summary>
/// The pen color and thickness choices in the drawing dialog. They are the same global settings as in Settings, so a drawn
/// cross and a generated one always match; color follows the same Personalization gate, thickness is open to everyone.
/// </summary>
public sealed partial class PenPickerViewModel : ObservableObject
{
    private readonly IStringLocalizer _localizer;
    private readonly IAppPreferences _preferences;
    private readonly IMessenger _messenger;
    private readonly IEntitlementService _entitlements;
    private bool _isRefreshing;

    public PenPickerViewModel(IStringLocalizer localizer, IAppPreferences preferences, IMessenger messenger, IEntitlementService entitlements)
    {
        _localizer = localizer;
        _preferences = preferences;
        _messenger = messenger;
        _entitlements = entitlements;
        MarkerSwatches = [.. Enum.GetValues<MarkerColor>().Select(c => new MarkerSwatch(c, localizer[$"MarkerColor_{c}"]))];
        Thicknesses = [.. Enum.GetValues<PenThickness>().Select(t => new PenThicknessOption(t, localizer[$"PenThickness_{t}"]))];
    }

    public MarkerSwatch[] MarkerSwatches { get; }

    public PenThicknessOption[] Thicknesses { get; }

    public bool CanChangeMarkerColor => FeatureGate.CanUse(ProFeature.Personalization, _entitlements.IsPro);

    /// <summary>Shows the "Unlock with Pro" hint under the swatches.</summary>
    public bool IsMarkerColorLocked => !CanChangeMarkerColor;

    /// <summary>Screen-reader explanation for a disabled color row; empty while it works.</summary>
    public string ColorHelpText => IsMarkerColorLocked ? _localizer["PenColorLockedHelp"].Value : string.Empty;

    /// <summary>Two-way target for the swatch row; a lapsed user sees (and keeps) Auto.</summary>
    public MarkerSwatch? SelectedMarkerSwatch
    {
        get => MarkerSwatches.FirstOrDefault(s => s.Color == ShownColor);
        set
        {
            if (_isRefreshing || value is null || !CanChangeMarkerColor || value.Color == _preferences.MarkerColor)
            {
                return;
            }

            _preferences.MarkerColor = value.Color;
            _messenger.Send(new MarkerColorChangedMessage(value.Color));
            MarkSelected();
        }
    }

    public PenThicknessOption? SelectedThickness
    {
        get => Thicknesses.FirstOrDefault(t => t.Thickness == _preferences.PenThickness);
        set
        {
            if (_isRefreshing || value is null || value.Thickness == _preferences.PenThickness)
            {
                return;
            }

            _preferences.PenThickness = value.Thickness;
            _messenger.Send(new PenThicknessChangedMessage(value.Thickness));
            MarkSelected();
        }
    }

    private MarkerColor ShownColor => FeatureGate.EffectiveMarkerColor(_preferences.MarkerColor, _entitlements.IsPro);

    /// <summary>Re-reads the settings each time the dialog opens: Settings, sync or a lapsed Pro may have changed them.</summary>
    public void Refresh()
    {
        _isRefreshing = true;
        try
        {
            MarkSelected();
            OnPropertyChanged(nameof(CanChangeMarkerColor));
            OnPropertyChanged(nameof(IsMarkerColorLocked));
            OnPropertyChanged(nameof(ColorHelpText));
            OnPropertyChanged(nameof(SelectedMarkerSwatch));
            OnPropertyChanged(nameof(SelectedThickness));
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private void MarkSelected()
    {
        foreach (var swatch in MarkerSwatches)
        {
            swatch.IsSelected = swatch.Color == ShownColor;
        }

        foreach (var option in Thicknesses)
        {
            option.IsSelected = option.Thickness == _preferences.PenThickness;
        }
    }
}
