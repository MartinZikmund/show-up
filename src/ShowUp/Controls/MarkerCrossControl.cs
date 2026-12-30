using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Path = Microsoft.UI.Xaml.Shapes.Path;
using ShowUp.Core.Marking;
using ShowUp.Services.Marking;

namespace ShowUp.Controls;

/// <summary>
/// Hand-drawn marker X: <see cref="Strokes"/> 1 draws the top-left to bottom-right diagonal, 2 completes the X.
/// Increases animate stroke by stroke (with sound + haptics), decreases redraw instantly.
/// <see cref="Inks"/> adds the user's drawn crosses on top, scaled to the control, so a mixed day shows both:
/// the control must fill the whole cell, or the ink lands shrunk and offset.
/// </summary>
[TemplatePart(Name = FirstPartName, Type = typeof(Path))]
[TemplatePart(Name = SecondPartName, Type = typeof(Path))]
[TemplatePart(Name = InkPartName, Type = typeof(InkView))]
public sealed partial class MarkerCrossControl : Control
{
    private static readonly TimeSpan StrokeDuration = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan StrokeGap = TimeSpan.FromMilliseconds(90);

    // The outer bristles of a bowed stroke are a little longer than its middle
    private const double BristleSlack = 1.05;

    private const string FirstPartName = "PART_First";
    private const string SecondPartName = "PART_Second";
    private const string InkPartName = "PART_Ink";

    public static readonly DependencyProperty StrokesProperty = DependencyProperty.Register(
        nameof(Strokes), typeof(int), typeof(MarkerCrossControl),
        new PropertyMetadata(0, (d, e) => ((MarkerCrossControl)d).OnStrokesChanged((int)e.OldValue, (int)e.NewValue)));

    public static readonly DependencyProperty SeedProperty = DependencyProperty.Register(
        nameof(Seed), typeof(int), typeof(MarkerCrossControl),
        new PropertyMetadata(0, (d, _) => ((MarkerCrossControl)d).Redraw()));

    public static readonly DependencyProperty MarkerBrushProperty = DependencyProperty.Register(
        nameof(MarkerBrush), typeof(Brush), typeof(MarkerCrossControl), new PropertyMetadata(null));

    public static readonly DependencyProperty StrokeThicknessScaleProperty = DependencyProperty.Register(
        nameof(StrokeThicknessScale), typeof(double), typeof(MarkerCrossControl),
        new PropertyMetadata(1.0, (d, _) => ((MarkerCrossControl)d).Redraw()));

    public static readonly DependencyProperty InksProperty = DependencyProperty.Register(
        nameof(Inks), typeof(IReadOnlyList<string>), typeof(MarkerCrossControl),
        new PropertyMetadata(null, (d, _) => ((MarkerCrossControl)d).UpdateInk()));

    public static readonly DependencyProperty AnimateChangesProperty = DependencyProperty.Register(
        nameof(AnimateChanges), typeof(bool), typeof(MarkerCrossControl), new PropertyMetadata(true));

    private readonly List<Storyboard> _running = [];
    private readonly List<DispatcherQueueTimer> _pendingFeedback = [];
    private Path?[] _parts = new Path?[2];
    private InkView? _ink;
    private int? _pendingAnimationFrom;
    private IMarkingFeedback? _feedback;
    private double _drawnScale = double.NaN;

    public MarkerCrossControl()
    {
        SizeChanged += (_, _) => OnSizeChanged();
        Loaded += (_, _) =>
        {
            PenThicknessScale.Changed += OnPenThicknessChanged;

            // Loaded can land after the first SizeChanged already started the draw: only catch up on a pen change
            // missed while unloaded, never cut a running animation short.
            if (_drawnScale != PenThicknessScale.Current && _running.Count == 0)
            {
                Redraw();
            }
        };
        Unloaded += (_, _) =>
        {
            PenThicknessScale.Changed -= OnPenThicknessChanged;
            StopAnimations();
        };
    }

    /// <summary>Raised when the strokes from the last increase have finished drawing (immediately when not animated).</summary>
    public event TypedEventHandler<MarkerCrossControl, object?>? StrokesDrawn;

    public int Strokes
    {
        get => (int)GetValue(StrokesProperty);
        set => SetValue(StrokesProperty, value);
    }

    public int Seed
    {
        get => (int)GetValue(SeedProperty);
        set => SetValue(SeedProperty, value);
    }

    public Brush? MarkerBrush
    {
        get => (Brush?)GetValue(MarkerBrushProperty);
        set => SetValue(MarkerBrushProperty, value);
    }

    public double StrokeThicknessScale
    {
        get => (double)GetValue(StrokeThicknessScaleProperty);
        set => SetValue(StrokeThicknessScaleProperty, value);
    }

    /// <summary>
    /// Drawn crosses (<see cref="InkCodec"/> JSON), one per session crossed by drawing. <see cref="Strokes"/>
    /// stays the count of generated strokes, so set it from the auto-crossed sessions only.
    /// </summary>
    public IReadOnlyList<string>? Inks
    {
        get => (IReadOnlyList<string>?)GetValue(InksProperty);
        set => SetValue(InksProperty, value);
    }

    public bool AnimateChanges
    {
        get => (bool)GetValue(AnimateChangesProperty);
        set => SetValue(AnimateChangesProperty, value);
    }

    private static int ClampStrokes(int value) => Math.Clamp(value, 0, 2);

    private static bool AnimationsEnabled => App.Current.Services.GetService<IMotionPreference>()?.AnimationsEnabled ?? true;

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _parts = [GetTemplateChild(FirstPartName) as Path, GetTemplateChild(SecondPartName) as Path];
        _ink = GetTemplateChild(InkPartName) as InkView;
        UpdateInk();

        // Resolve early: some heads load sounds asynchronously, and the first stroke shouldn't be silent.
        _feedback ??= App.Current.Services.GetService<IMarkingFeedback>();
        Redraw();
    }

    private void UpdateInk()
    {
        if (_ink is not null)
        {
            _ink.Strokes = Inks is { Count: > 0 } inks ? [.. inks.SelectMany(InkCodec.Decode)] : [];
        }
    }

    private void OnStrokesChanged(int oldValue, int newValue)
    {
        oldValue = ClampStrokes(oldValue);
        newValue = ClampStrokes(newValue);

        if (newValue > oldValue && AnimateChanges && AnimationsEnabled)
        {
            if (ActualWidth > 0 && ActualHeight > 0 && _parts[0] is not null)
            {
                Animate(oldValue, newValue);
            }
            else
            {
                // Not laid out yet: draw on the first size we get.
                _pendingAnimationFrom = oldValue;
            }

            return;
        }

        _pendingAnimationFrom = null;
        Redraw();
        StrokesDrawn?.Invoke(this, null);
    }

    private void OnSizeChanged()
    {
        if (_pendingAnimationFrom is { } from && ActualWidth > 0 && ActualHeight > 0)
        {
            _pendingAnimationFrom = null;
            var to = ClampStrokes(Strokes);
            if (to > from)
            {
                Animate(from, to);
            }
            else
            {
                Redraw();
                StrokesDrawn?.Invoke(this, null);
            }

            return;
        }

        RedrawLanding();
    }

    // Geometry is size- and width-dependent; a redraw mid-animation just lands the X and must still say it did.
    private void RedrawLanding()
    {
        var wasAnimating = _running.Count > 0;
        Redraw();
        if (wasAnimating)
        {
            StrokesDrawn?.Invoke(this, null);
        }
    }

    private void OnPenThicknessChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(RedrawLanding);

    private void Redraw()
    {
        StopAnimations();
        if (!TryLayout(out var strokes))
        {
            return;
        }

        var visible = ClampStrokes(Strokes);
        for (var i = 0; i < 2; i++)
        {
            SetStroke(i, strokes[i], visible > i);
        }
    }

    private void Animate(int from, int to)
    {
        StopAnimations();
        if (!TryLayout(out var strokes))
        {
            return;
        }

        for (var i = 0; i < 2; i++)
        {
            SetStroke(i, strokes[i], visible: i < from);
        }

        _feedback ??= App.Current.Services.GetService<IMarkingFeedback>();
        var delay = TimeSpan.Zero;
        Storyboard? last = null;
        for (var i = from; i < to; i++)
        {
            SetStroke(i, strokes[i], visible: true);
            last = AnimateStroke(i, strokes[i].Length, delay);
            ScheduleFeedback(delay);
            delay += StrokeDuration + StrokeGap;
        }

        if (last is not null)
        {
            last.Completed += (_, _) =>
            {
                // Stop releases the HoldEnd values, so a reused control starts its next draw from scratch.
                StopAnimations();
                StrokesDrawn?.Invoke(this, null);
            };
        }
    }

    private Storyboard AnimateStroke(int index, double length, TimeSpan delay)
    {
        Storyboard storyboard = new();
        if (_parts[index] is { } path)
        {
            // Dash lengths are in multiples of StrokeThickness. Hidden = the dash (and its round cap) sits
            // just before the start; the gap is longer than any bristle so nothing else peeks through.
            var unit = length * BristleSlack / path.StrokeThickness;
            var hidden = unit + 1;
            path.StrokeDashArray = [unit, unit + 2];
            path.StrokeDashOffset = hidden;

            DoubleAnimation animation = new()
            {
                From = hidden,
                To = 0,
                // On the child, not the storyboard: Uno ignores Storyboard.BeginTime.
                BeginTime = delay,
                Duration = StrokeDuration,
                EnableDependentAnimation = true,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            };
            Storyboard.SetTarget(animation, path);
            Storyboard.SetTargetProperty(animation, nameof(Shape.StrokeDashOffset));
            storyboard.Children.Add(animation);
        }

        _running.Add(storyboard);
        storyboard.Begin();
        return storyboard;
    }

    private void ScheduleFeedback(TimeSpan delay)
    {
        if (_feedback is not { } feedback)
        {
            return;
        }

        if (delay == TimeSpan.Zero)
        {
            feedback.StrokeDrawn();
            return;
        }

        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = delay;
        timer.IsRepeating = false;
        timer.Tick += (t, _) =>
        {
            t.Stop();
            _pendingFeedback.Remove(t);
            feedback.StrokeDrawn();
        };
        _pendingFeedback.Add(timer);
        timer.Start();
    }

    private void StopAnimations()
    {
        foreach (var storyboard in _running)
        {
            storyboard.Stop();
        }

        _running.Clear();
        foreach (var timer in _pendingFeedback)
        {
            timer.Stop();
        }

        _pendingFeedback.Clear();
        ClearDashes();
    }

    private void ClearDashes()
    {
        foreach (var path in _parts)
        {
            if (path is not null)
            {
                path.StrokeDashArray = [];
                path.StrokeDashOffset = 0;
            }
        }
    }

    private bool TryLayout(out MarkerStroke[] strokes)
    {
        var (width, height) = (ActualWidth, ActualHeight);
        if (width <= 0 || height <= 0 || _parts[0] is null)
        {
            strokes = [];
            return false;
        }

        var (first, second) = MarkerGeometry.ForCell(Seed, width, height);
        strokes = [first, second];
        _drawnScale = PenThicknessScale.Current;
        return true;
    }

    private void SetStroke(int index, MarkerStroke stroke, bool visible)
    {
        if (_parts[index] is not { } path)
        {
            return;
        }

        path.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible)
        {
            path.Data = null;
            return;
        }

        var thickness = BrushStroke.ThicknessFor(ActualWidth, ActualHeight, _drawnScale * StrokeThicknessScale);
        var count = BrushStroke.CountFor(ActualWidth, ActualHeight);
        BrushInk.Draw(path, BrushStroke.Bristles(stroke, thickness, count, Seed + index), thickness, count);
    }
}
