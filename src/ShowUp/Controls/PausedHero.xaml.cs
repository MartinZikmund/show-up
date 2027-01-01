using ShowUp.Core.ViewModels;

namespace ShowUp.Controls;

/// <summary>What today's photo says during a break: nothing here reads like a workout.</summary>
public sealed partial class PausedHero : UserControl
{
    private const double NarrowWidth = 600;

    public static readonly DependencyProperty HeroProperty = DependencyProperty.Register(
        nameof(Hero), typeof(TodayHeroViewModel), typeof(PausedHero), new PropertyMetadata(null));

    public PausedHero()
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

    // A phone has no room beside the text
    private void PlaceButton(bool below)
    {
        Grid.SetColumnSpan(Message, below ? 2 : 1);
        Grid.SetRow(BackButton, below ? 2 : 1);
        Grid.SetColumn(BackButton, below ? 0 : 1);
        Grid.SetColumnSpan(BackButton, below ? 2 : 1);
    }
}
