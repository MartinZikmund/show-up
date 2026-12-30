using Microsoft.UI.Xaml.Shapes;

namespace ShowUp.Controls;

/// <summary>Intensity as four rising bars. Always shown next to its name, so it stays out of the automation tree.</summary>
public sealed partial class IntensityBars : StackPanel
{
    private const int MaxLevel = 4;

    public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(
        nameof(Level), typeof(int), typeof(IntensityBars), new PropertyMetadata(0, (d, _) => ((IntensityBars)d).Update()));

    public static readonly DependencyProperty BarBrushProperty = DependencyProperty.Register(
        nameof(BarBrush), typeof(Brush), typeof(IntensityBars), new PropertyMetadata(null, (d, _) => ((IntensityBars)d).Update()));

    public IntensityBars()
    {
        Orientation = Orientation.Horizontal;
        Spacing = 2;
        for (int bar = 1; bar <= MaxLevel; bar++)
        {
            Children.Add(new Rectangle { Width = 4, Height = 2 + (bar * 3), RadiusX = 1, RadiusY = 1, VerticalAlignment = VerticalAlignment.Bottom });
        }

        Update();
    }

    /// <summary>1 to 4; 0 hides the bars.</summary>
    public int Level
    {
        get => (int)GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    public Brush? BarBrush
    {
        get => (Brush?)GetValue(BarBrushProperty);
        set => SetValue(BarBrushProperty, value);
    }

    private void Update()
    {
        Visibility = Level > 0 ? Visibility.Visible : Visibility.Collapsed;
        for (int i = 0; i < Children.Count; i++)
        {
            var bar = (Rectangle)Children[i];
            bar.Fill = BarBrush;
            bar.Opacity = i < Level ? 1 : 0.2;
        }
    }
}
