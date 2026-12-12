using CommunityToolkit.Mvvm.Messaging;
using ShowUp.Core.Entitlements;
using ShowUp.Core.Marking;
using ShowUp.Core.Messages;
using Microsoft.UI.Dispatching;
using ShowUp.Services.Entitlements;
using ShowUp.Services.Settings;

namespace ShowUp.Services.Marking;

/// <summary>
/// Paints the chosen marker color into the app's <c>MarkerBrush</c> and <c>MarkerBleedBrush</c> in the Light and
/// Dark theme dictionaries. Every consumer holds those same brush instances, so they all repaint at once.
/// High Contrast keeps its system colors.
/// </summary>
public sealed class MarkerBrushUpdater : IRecipient<MarkerColorChangedMessage>, IRecipient<PenThicknessChangedMessage>
{
    private readonly IAppPreferences _preferences;
    private readonly IEntitlementService _entitlements;
    private readonly DispatcherQueue? _dispatcher = DispatcherQueue.GetForCurrentThread();

    public MarkerBrushUpdater(IAppPreferences preferences, IMessenger messenger, IEntitlementService entitlements)
    {
        _preferences = preferences;
        _entitlements = entitlements;
        messenger.RegisterAll(this);
        entitlements.Changed += (_, _) => Apply();
    }

    // Lapsed users keep their stored choice but get the default ink until they are Pro again.
    public void Apply()
    {
        Apply(FeatureGate.EffectiveMarkerColor(_preferences.MarkerColor, _entitlements.IsPro));
        PenThicknessScale.Set(_preferences.PenThickness);
    }

    // A reload after a sync or sign-in can send it off the UI thread.
    public void Receive(MarkerColorChangedMessage message) =>
        UiDispatch.Run(_dispatcher, () => Apply(FeatureGate.EffectiveMarkerColor(message.Color, _entitlements.IsPro)));

    public void Receive(PenThicknessChangedMessage message) =>
        UiDispatch.Run(_dispatcher, () => PenThicknessScale.Set(message.Thickness));

    private static void Apply(MarkerColor color)
    {
        var (light, dark) = MarkerPalette.Resolve(color);
        var (lightBleed, darkBleed) = MarkerPalette.ResolveBleed(color);
        Set(Application.Current.Resources, "Light", "MarkerBrush", light);
        Set(Application.Current.Resources, "Light", "MarkerBleedBrush", lightBleed);
        Set(Application.Current.Resources, "Dark", "MarkerBrush", dark);
        Set(Application.Current.Resources, "Dark", "MarkerBleedBrush", darkBleed);
    }

    private static bool Set(ResourceDictionary dictionary, string theme, string key, Windows.UI.Color color)
    {
        if (dictionary.ThemeDictionaries.TryGetValue(theme, out var themed)
            && themed is ResourceDictionary themeDictionary
            && themeDictionary.TryGetValue(key, out var brush)
            && brush is SolidColorBrush solid)
        {
            solid.Color = color;
            return true;
        }

        foreach (var merged in dictionary.MergedDictionaries)
        {
            if (Set(merged, theme, key, color))
            {
                return true;
            }
        }

        return false;
    }
}
