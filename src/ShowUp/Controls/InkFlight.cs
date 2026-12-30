using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI;

namespace ShowUp.Controls;

/// <summary>Flies a copy of the photo's cross into its calendar day.</summary>
internal static class InkFlight
{
    private static readonly TimeSpan _time = TimeSpan.FromMilliseconds(440);

    /// <param name="landingColor">The day's colour: white ink would vanish on a light page.</param>
    /// <param name="layer">An empty layer over both, scrolling with them.</param>
    public static Task PlayAsync(MarkerCrossControl from, CalendarDayCell to, Color landingColor, Canvas layer)
    {
        if (to.MarkBounds(layer) is not { } target || from.ActualWidth <= 0)
        {
            return Task.CompletedTask;
        }

        var start = from.TransformToVisual(layer).TransformPoint(default);
        CompositeTransform move = new();
        SolidColorBrush ink = new((from.MarkerBrush as SolidColorBrush)?.Color ?? landingColor);
        MarkerCrossControl copy = new()
        {
            Width = from.ActualWidth,
            Height = from.ActualHeight,
            AnimateChanges = false,
            Seed = from.Seed,
            Inks = from.Inks,
            Strokes = from.Strokes,
            MarkerBrush = ink,
            RenderTransform = move,
        };
        AutomationProperties.SetAccessibilityView(copy, AccessibilityView.Raw);
        Canvas.SetLeft(copy, start.X);
        Canvas.SetTop(copy, start.Y);
        layer.Children.Add(copy);

        TaskCompletionSource landed = new();
        Storyboard flight = new();
        var scale = target.Width / from.ActualWidth;
        Add(flight, move, nameof(CompositeTransform.TranslateX), target.X - start.X);
        Add(flight, move, nameof(CompositeTransform.TranslateY), target.Y - start.Y);
        Add(flight, move, nameof(CompositeTransform.ScaleX), scale);
        Add(flight, move, nameof(CompositeTransform.ScaleY), scale);
        ColorAnimation tint = new() { To = landingColor, Duration = _time, EnableDependentAnimation = true };
        Storyboard.SetTarget(tint, ink);
        Storyboard.SetTargetProperty(tint, nameof(SolidColorBrush.Color));
        flight.Children.Add(tint);

        void Finish()
        {
            layer.Children.Remove(copy);
            landed.TrySetResult();
        }

        // Leaving the page stops the storyboard without completing it
        copy.Unloaded += (_, _) => landed.TrySetResult();
        flight.Completed += (_, _) => Finish();
        flight.Begin();
        return landed.Task;
    }

    private static void Add(Storyboard storyboard, DependencyObject target, string property, double to)
    {
        DoubleAnimation animation = new() { To = to, Duration = _time, EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        storyboard.Children.Add(animation);
    }
}
