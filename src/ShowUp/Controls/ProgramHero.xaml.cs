using Microsoft.UI;
#if !HAS_UNO
using Microsoft.UI.System;
#endif
using ShowUp.Core.Catalog;
using Windows.UI.ViewManagement;

namespace ShowUp.Controls;

/// <summary>A program's cover: publisher, name and schedule on a gradient from its accent colour.</summary>
public sealed partial class ProgramHero : UserControl
{
    public static readonly DependencyProperty ProgramNameProperty = Register(nameof(ProgramName), "");
    public static readonly DependencyProperty CaptionProperty = Register(nameof(Caption), "");
    public static readonly DependencyProperty AccentColorProperty = Register(nameof(AccentColor), "", (d, _) => ((ProgramHero)d).UpdateColors());
    public static readonly DependencyProperty TitleFontSizeProperty = Register(nameof(TitleFontSize), 32d);
    public static readonly DependencyProperty ScheduleHeightProperty = Register(nameof(ScheduleHeight), 74d);
    public static readonly DependencyProperty IsCommunityVerifiedProperty = Register(nameof(IsCommunityVerified), false);
    public static readonly DependencyProperty CommunityTooltipProperty = Register(nameof(CommunityTooltip), "");

    private readonly AccessibilitySettings _accessibility = new();
#if !HAS_UNO
    // AccessibilitySettings.HighContrastChanged needs a CoreWindow, which WinAppSDK windows don't have - subscribing throws.
    private ThemeSettings? _themeSettings;
#endif

    public ProgramHero()
    {
        InitializeComponent();
        UpdateColors();
        Loaded += (_, _) =>
        {
            SubscribeHighContrastChanged();
            UpdateColors();
        };
        Unloaded += (_, _) => UnsubscribeHighContrastChanged();
    }

#if HAS_UNO
    private void SubscribeHighContrastChanged() => _accessibility.HighContrastChanged += OnHighContrastChanged;

    private void UnsubscribeHighContrastChanged() => _accessibility.HighContrastChanged -= OnHighContrastChanged;
#else
    private void SubscribeHighContrastChanged()
    {
        if (_themeSettings is null && XamlRoot?.ContentIslandEnvironment is { } environment)
        {
            _themeSettings = ThemeSettings.CreateForWindowId(environment.AppWindowId);
            _themeSettings.Changed += OnHighContrastChanged;
        }
    }

    private void UnsubscribeHighContrastChanged()
    {
        if (_themeSettings is not null)
        {
            _themeSettings.Changed -= OnHighContrastChanged;
            _themeSettings = null;
        }
    }
#endif

    private void OnHighContrastChanged(object sender, object args) =>
        DispatcherQueue.TryEnqueue(UpdateColors);

    public string ProgramName
    {
        get => (string)GetValue(ProgramNameProperty);
        set => SetValue(ProgramNameProperty, value);
    }

    /// <summary>The publisher, or "My schedule".</summary>
    public string Caption
    {
        get => (string)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    /// <summary>Hex colour such as "#C8102E".</summary>
    public string AccentColor
    {
        get => (string)GetValue(AccentColorProperty);
        set => SetValue(AccentColorProperty, value);
    }

    /// <summary>The schedule drawn under the name; empty draws none.</summary>
    public IReadOnlyList<ProgramDayKind> Days
    {
        get => Schedule.Days;
        set => Schedule.Days = value;
    }

    public double ScheduleHeight
    {
        get => (double)GetValue(ScheduleHeightProperty);
        set => SetValue(ScheduleHeightProperty, value);
    }

    public bool IsCommunityVerified
    {
        get => (bool)GetValue(IsCommunityVerifiedProperty);
        set => SetValue(IsCommunityVerifiedProperty, value);
    }

    public string CommunityTooltip
    {
        get => (string)GetValue(CommunityTooltipProperty);
        set => SetValue(CommunityTooltipProperty, value);
    }

    public double TitleFontSize
    {
        get => (double)GetValue(TitleFontSizeProperty);
        set => SetValue(TitleFontSizeProperty, value);
    }

    private static DependencyProperty Register<T>(string name, T defaultValue, PropertyChangedCallback? changed = null) =>
        DependencyProperty.Register(name, typeof(T), typeof(ProgramHero), new PropertyMetadata(defaultValue, changed));

    private void UpdateColors()
    {
        if (_accessibility.HighContrast)
        {
            Backdrop.Visibility = Visibility.Collapsed;
            SetForeground((Brush)Application.Current.Resources["SystemColorWindowTextColorBrush"]);
            return;
        }

        var palette = ProgramPalette.For(AccentColor);
        Backdrop.Visibility = Visibility.Visible;
        Backdrop.Background = Glow(palette);
        SetForeground(new SolidColorBrush(palette.Text));
    }

    private void SetForeground(Brush brush)
    {
        CaptionText.Foreground = brush;
        NameText.Foreground = brush;
        MarkIcon.Foreground = brush;
        Schedule.CellBrush = brush;
    }

    // Light falls in from the top right; under white text it's a shadow from the bottom left instead.
    private static RadialGradientBrush Glow(ProgramPalette palette)
    {
        Point corner = palette.HasWhiteText ? new(0, 1) : new(1, 0);
        return new RadialGradientBrush
        {
            Center = corner,
            GradientOrigin = corner,
            RadiusX = 0.9,
            RadiusY = 1.2,
            GradientStops =
            {
                new GradientStop { Offset = 0, Color = palette.Glow },
                new GradientStop { Offset = 1, Color = palette.Base },
            },
        };
    }
}
