using CommunityToolkit.WinUI.Lottie;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Markup;
using ShowUp.Core.Playful;
using Windows.UI.ViewManagement;

namespace ShowUp.Controls;

/// <summary>
/// A bundled Lottie animation as decoration: never hit-tested, out of the automation tree, resting on its still frame
/// with reduced motion, and swapped for <see cref="Fallback"/> (or hidden) in high contrast.
/// </summary>
public sealed partial class PlayfulAnimation : Grid
{
    public static readonly DependencyProperty AssetProperty = DependencyProperty.Register(
        nameof(Asset), typeof(PlayfulAsset), typeof(PlayfulAnimation), new PropertyMetadata(PlayfulAsset.Fire, OnSourceChanged));

    public static readonly DependencyProperty PlaybackProperty = DependencyProperty.Register(
        nameof(Playback), typeof(PlayfulPlayback), typeof(PlayfulAnimation), new PropertyMetadata(PlayfulPlayback.Once, OnStateChanged));

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(PlayfulAnimation), new PropertyMetadata(true, OnStateChanged));

    public static readonly DependencyProperty FallbackProperty = DependencyProperty.Register(
        nameof(Fallback), typeof(UIElement), typeof(PlayfulAnimation), new PropertyMetadata(null, OnFallbackChanged));

    private AnimatedVisualPlayer? _player;
    private bool _sourceSet;
    private int _generation;
    private PlayfulPresentation _presentation;

    public PlayfulAnimation()
    {
        IsHitTestVisible = false;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        Loaded += (_, _) => Apply();
        Unloaded += (_, _) => Rest();
        ActualThemeChanged += (_, _) => Apply();
    }

    public PlayfulAsset Asset
    {
        get => (PlayfulAsset)GetValue(AssetProperty);
        set => SetValue(AssetProperty, value);
    }

    public PlayfulPlayback Playback
    {
        get => (PlayfulPlayback)GetValue(PlaybackProperty);
        set => SetValue(PlaybackProperty, value);
    }

    /// <summary>False rests on the still frame (a flame with no streak).</summary>
    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <summary>Shown in high contrast instead of the emoji.</summary>
    public UIElement? Fallback
    {
        get => (UIElement?)GetValue(FallbackProperty);
        set => SetValue(FallbackProperty, value);
    }

    /// <summary>Plays again from the start, for a host that stays loaded between moments.</summary>
    public void Replay() => Apply();

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (PlayfulAnimation)d;
        control._sourceSet = false;
        control.Apply();
    }

    private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((PlayfulAnimation)d).Apply();

    private static void OnFallbackChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (PlayfulAnimation)d;
        if (e.OldValue is UIElement old)
        {
            control.Children.Remove(old);
        }

        if (e.NewValue is UIElement fallback)
        {
            AutomationProperties.SetAccessibilityView(fallback, AccessibilityView.Raw);
            control.Children.Insert(0, fallback);
        }

        control.Apply();
    }

    private void Apply()
    {
        if (!IsLoaded)
        {
            return;
        }

        var presentation = _presentation = PlayfulMotion.Decide(Playback, IsActive, AnimationsEnabled, IsHighContrast, Fallback is not null);
        Visibility = presentation == PlayfulPresentation.Hidden ? Visibility.Collapsed : Visibility.Visible;
        if (presentation is PlayfulPresentation.Hidden or PlayfulPresentation.Fallback)
        {
            Rest();
            if (_player is not null)
            {
                _player.Visibility = Visibility.Collapsed;
            }

            SetFallbackVisible(true);
            return;
        }

        var player = EnsurePlayer();
        player.Visibility = Visibility.Visible;
        SetFallbackVisible(false);

        var generation = ++_generation;
        double rest = PlayfulAssets.RestProgress(Asset);
        switch (presentation)
        {
            case PlayfulPresentation.Loop:
                _ = player.PlayAsync(0, 1, looped: true);
                break;
            case PlayfulPresentation.Once:
                PlayOnce(player, rest, generation);
                break;
            default:
                player.SetProgress(rest);
                break;
        }
    }

    // One full cycle that starts and ends on the still frame, so nothing jumps when it stops.
    private async void PlayOnce(AnimatedVisualPlayer player, double rest, int generation)
    {
        try
        {
            if (rest > 0)
            {
                await player.PlayAsync(rest, 1, looped: false);
                if (generation != _generation)
                {
                    return;
                }
            }

            await player.PlayAsync(0, rest > 0 ? rest : 1, looped: false);
        }
        catch (Exception)
        {
            // Decoration: a failed play leaves whatever frame is showing.
        }
    }

    private void Rest()
    {
        _generation++;
        _player?.SetProgress(PlayfulAssets.RestProgress(Asset));
    }

    private AnimatedVisualPlayer EnsurePlayer()
    {
        if (_player is null)
        {
            _player = new AnimatedVisualPlayer { AutoPlay = false, IsHitTestVisible = false };
            AutomationProperties.SetAccessibilityView(_player, AccessibilityView.Raw);
            _player.RegisterPropertyChangedCallback(AnimatedVisualPlayer.IsAnimatedVisualLoadedProperty, OnAnimatedVisualLoadedChanged);
            Children.Add(_player);
        }

        if (!_sourceSet)
        {
            _sourceSet = true;

            // The player's own failure path: shown whenever the source can't produce a visual.
            _player.FallbackContent = StillTemplate(Asset);
            LottieVisualSource source = new();
            _player.Source = source;
            Load(_player, source, Asset);
        }

        return _player;
    }

    private async void Load(AnimatedVisualPlayer player, LottieVisualSource source, PlayfulAsset asset)
    {
        try
        {
            await source.SetSourceAsync(PlayfulAssets.Uri(asset));
        }
        catch (Exception ex)
        {
            Log?.LogWarning(ex, "Animation {Asset} failed to load; showing its still image.", asset);
            return;
        }

        // The player builds the visual when the source invalidates; check after that has run.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!player.IsAnimatedVisualLoaded && ReferenceEquals(player.Source, source))
            {
                Log?.LogWarning("Animation {Asset} produced no visual ({Diagnostics}); showing its still image.", asset, player.Diagnostics);
            }
        });
    }

    private static DataTemplate StillTemplate(PlayfulAsset asset) => (DataTemplate)XamlReader.Load(
        $"""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
            <Image Source="{PlayfulAssets.StillUri(asset)}" Stretch="Uniform" />
        </DataTemplate>
        """);

    private static ILogger<PlayfulAnimation>? Log => App.Current.Services.GetService<ILogger<PlayfulAnimation>>();

    private void OnAnimatedVisualLoadedChanged(DependencyObject sender, DependencyProperty property)
    {
        if (_player is not { IsAnimatedVisualLoaded: true } player)
        {
            return;
        }

        // A still frame set before the visual existed may not have stuck. A pending play starts by itself.
        if (_presentation == PlayfulPresentation.Still)
        {
            player.SetProgress(PlayfulAssets.RestProgress(Asset));
        }
    }

    private void SetFallbackVisible(bool visible)
    {
        if (Fallback is { } fallback)
        {
            fallback.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private static bool AnimationsEnabled => App.Current.Services.GetService<IMotionPreference>()?.AnimationsEnabled ?? true;

    private static readonly Lazy<AccessibilitySettings?> _accessibility = new(() =>
    {
        try
        {
            return new AccessibilitySettings();
        }
        catch
        {
            return null;
        }
    });

    private static bool IsHighContrast => _accessibility.Value?.HighContrast ?? false;
}
