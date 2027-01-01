using Microsoft.UI.Xaml.Media.Imaging;
using ShowUp.Core.Catalog;
using ShowUp.Core.ViewModels;

namespace ShowUp.Controls;

/// <summary>Stands in for today's photo during a break: ice over the picture, and nothing that reads like a workout.</summary>
public sealed partial class FrozenHero : UserControl
{
    private const double NarrowWidth = 600;
    private string _photoKey = "";

    public static readonly DependencyProperty HeroProperty = DependencyProperty.Register(
        nameof(Hero), typeof(TodayHeroViewModel), typeof(FrozenHero), new PropertyMetadata(null));

    public FrozenHero()
    {
        InitializeComponent();
        SizeChanged += (_, e) => PlaceButton(e.NewSize.Width < NarrowWidth);
    }

    public TodayHeroViewModel? Hero
    {
        get => (TodayHeroViewModel?)GetValue(HeroProperty);
        set => SetValue(HeroProperty, value);
    }

    /// <summary>"16-day streak  ·  24 to go".</summary>
    public static string Facts(int streak, string? streakText, string? toGo) =>
        string.Join("  ·  ", new[] { streak > 0 ? streakText : null, toGo }.Where(t => !string.IsNullOrEmpty(t)));

    public void ShowPhoto(string key)
    {
        if (key == _photoKey)
        {
            return;
        }

        _photoKey = key;
        Photo.Background = key.Length == 0 ? null : new ImageBrush
        {
            ImageSource = new BitmapImage(new Uri($"ms-appx:///{ProgramPhotos.PathOf(key)}")),
            Stretch = Stretch.UniformToFill,
            AlignmentX = AlignmentX.Right,
            AlignmentY = AlignmentY.Top,
        };
    }

    // A phone has no room beside the text
    private void PlaceButton(bool below)
    {
        Grid.SetRow(BackButton, below ? 2 : 1);
        Grid.SetColumn(BackButton, below ? 0 : 1);
        Grid.SetColumnSpan(BackButton, below ? 2 : 1);
    }
}
