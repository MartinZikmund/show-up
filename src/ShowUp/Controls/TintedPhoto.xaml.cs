using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using ShowUp.Core.Catalog;
using ShowUp.Core.Services;

namespace ShowUp.Controls;

public enum PhotoShade
{
    /// <summary>Dark at the bottom, for a name on a small tile.</summary>
    Tile,

    /// <summary>Also dark on the left and at the top, for text over the whole picture.</summary>
    Hero,
}

/// <summary>A black and white program photo washed in the program's colour. Safe for white text; the text itself is the caller's.</summary>
public sealed partial class TintedPhoto : UserControl
{
    private const double Tinted = 0.42;
    private const double Flooded = 0.82;
    private const int TileDecodeWidth = 720;
    private static readonly TimeSpan _floodTime = TimeSpan.FromMilliseconds(300);

    public static readonly DependencyProperty PhotoKeyProperty = Register(nameof(PhotoKey), "", (d, _) => ((TintedPhoto)d).UpdatePhoto());
    public static readonly DependencyProperty AccentColorProperty = Register(nameof(AccentColor), "", (d, _) => ((TintedPhoto)d).UpdateColors());
    public static readonly DependencyProperty IsFloodedProperty = Register(nameof(IsFlooded), false, (d, _) => ((TintedPhoto)d).UpdateFlood());
    public static readonly DependencyProperty ShadeStyleProperty = Register(nameof(ShadeStyle), PhotoShade.Tile, (d, _) => ((TintedPhoto)d).UpdateShade());

    private Storyboard? _flood;

    public TintedPhoto()
    {
        InitializeComponent();
        UpdateColors();
    }

    /// <summary>A <see cref="ProgramPhotos"/> key; empty shows only the colour.</summary>
    public string PhotoKey
    {
        get => (string)GetValue(PhotoKeyProperty);
        set => SetValue(PhotoKeyProperty, value);
    }

    /// <summary>Hex colour such as "#C8102E".</summary>
    public string AccentColor
    {
        get => (string)GetValue(AccentColorProperty);
        set => SetValue(AccentColorProperty, value);
    }

    /// <summary>The done state: the colour takes over the picture.</summary>
    public bool IsFlooded
    {
        get => (bool)GetValue(IsFloodedProperty);
        set => SetValue(IsFloodedProperty, value);
    }

    public PhotoShade ShadeStyle
    {
        get => (PhotoShade)GetValue(ShadeStyleProperty);
        set => SetValue(ShadeStyleProperty, value);
    }

    private static bool AnimationsEnabled => App.Current.Services.GetService<IMotionPreference>()?.AnimationsEnabled ?? true;

    private static DependencyProperty Register<T>(string name, T defaultValue, PropertyChangedCallback changed) =>
        DependencyProperty.Register(name, typeof(T), typeof(TintedPhoto), new PropertyMetadata(defaultValue, changed));

    private void UpdatePhoto()
    {
        if (string.IsNullOrEmpty(PhotoKey))
        {
            Photo.Background = null;
            return;
        }

        BitmapImage image = new();
        if (ShadeStyle == PhotoShade.Tile)
        {
            image.DecodePixelWidth = TileDecodeWidth;
        }

        image.UriSource = new($"ms-appx:///{ProgramPhotos.PathOf(PhotoKey)}");

        // People stand right of centre with their head near the top: a narrow crop keeps the right side, a wide one the top
        Photo.Background = new ImageBrush
        {
            ImageSource = image,
            Stretch = Stretch.UniformToFill,
            AlignmentX = AlignmentX.Right,
            AlignmentY = AlignmentY.Top,
        };
    }

    private void UpdateColors()
    {
        // Deep, not Base: the backdrop carries white text too while there is no photo
        SolidColorBrush deep = new(ProgramPalette.For(AccentColor).Deep);
        Backdrop.Background = deep;
        Tint.Background = deep;
    }

    private void UpdateShade()
    {
        HeroShades.Visibility = ShadeStyle == PhotoShade.Hero ? Visibility.Visible : Visibility.Collapsed;
        UpdatePhoto();
    }

    private void UpdateFlood()
    {
        double target = IsFlooded ? Flooded : Tinted;

        // Read before stopping: the value on screen, not the last target
        double from = Tint.Opacity;
        _flood?.Stop();
        Tint.Opacity = target;
        if (!IsLoaded || !AnimationsEnabled)
        {
            return;
        }

        DoubleAnimation fade = new() { From = from, To = target, Duration = _floodTime };
        Storyboard.SetTarget(fade, Tint);
        Storyboard.SetTargetProperty(fade, "Opacity");
        _flood = new() { Children = { fade }, FillBehavior = FillBehavior.Stop };
        _flood.Begin();
    }
}
