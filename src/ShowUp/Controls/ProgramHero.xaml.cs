
namespace ShowUp.Controls;

/// <summary>A program's cover: publisher and name on its tinted photo.</summary>
public sealed partial class ProgramHero : UserControl
{
    public static readonly DependencyProperty ProgramNameProperty = Register(nameof(ProgramName), "");
    public static readonly DependencyProperty CaptionProperty = Register(nameof(Caption), "");
    public static readonly DependencyProperty AccentColorProperty = Register(nameof(AccentColor), "");
    public static readonly DependencyProperty PhotoKeyProperty = Register(nameof(PhotoKey), "");
    public static readonly DependencyProperty ShadeStyleProperty = Register(nameof(ShadeStyle), PhotoShade.Tile);
    public static readonly DependencyProperty TitleFontSizeProperty = Register(nameof(TitleFontSize), 36d);
    public static readonly DependencyProperty IsCommunityVerifiedProperty = Register(nameof(IsCommunityVerified), false);
    public static readonly DependencyProperty CommunityTooltipProperty = Register(nameof(CommunityTooltip), "");

    public ProgramHero() => InitializeComponent();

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

    /// <summary>A <see cref="ShowUp.Core.Catalog.ProgramPhotos"/> key.</summary>
    public string PhotoKey
    {
        get => (string)GetValue(PhotoKeyProperty);
        set => SetValue(PhotoKeyProperty, value);
    }

    /// <summary>Tile for a card in a grid, Hero for a page-wide cover.</summary>
    public PhotoShade ShadeStyle
    {
        get => (PhotoShade)GetValue(ShadeStyleProperty);
        set => SetValue(ShadeStyleProperty, value);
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

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(ProgramHero), new PropertyMetadata(defaultValue));

    // Invariant: Turkish would turn the English names into "PİYO"
    public static string Upper(string text) => text.ToUpperInvariant();
}
