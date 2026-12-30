using ShowUp.Core.Marking;
using ShowUp.Services.Marking;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace ShowUp.Controls;

/// <summary>Shows the user's ink as brush strokes (<see cref="BrushStroke"/>), scaled to the control.</summary>
public sealed partial class InkView : Canvas
{
    public static readonly DependencyProperty MarkerBrushProperty = DependencyProperty.Register(
        nameof(MarkerBrush), typeof(Brush), typeof(InkView),
        new PropertyMetadata(null, (d, _) => ((InkView)d).Restyle()));

    private readonly List<Path> _paths = [];
    private IReadOnlyList<InkStroke> _strokes = [];
    private bool _isUniform;

    public InkView()
    {
        IsHitTestVisible = false;
        SizeChanged += (_, _) => Redraw();
        Loaded += (_, _) =>
        {
            PenThicknessScale.Changed += OnPenThicknessChanged;
            Redraw();
        };
        Unloaded += (_, _) => PenThicknessScale.Changed -= OnPenThicknessChanged;
    }

    public Brush? MarkerBrush
    {
        get => (Brush?)GetValue(MarkerBrushProperty);
        set => SetValue(MarkerBrushProperty, value);
    }

    /// <summary>1 is the shorter side on both axes, for ink drawn on a wide photo; otherwise each axis has its own 0..1.</summary>
    public bool IsUniform
    {
        get => _isUniform;
        set
        {
            _isUniform = value;
            Redraw();
        }
    }

    public IReadOnlyList<InkStroke> Strokes
    {
        get => _strokes;
        set
        {
            _strokes = value ?? [];
            Redraw();
        }
    }

    /// <summary>Cheap live update while a stroke grows: syncs the path count and redraws only the last stroke.</summary>
    public void RefreshLast()
    {
        if (_paths.Count != _strokes.Count || _strokes.Count == 0)
        {
            Redraw();
            return;
        }

        DrawStroke(_strokes.Count - 1);
    }

    private void OnPenThicknessChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(Redraw);

    private void Redraw()
    {
        while (_paths.Count > _strokes.Count)
        {
            Children.Remove(_paths[^1]);
            _paths.RemoveAt(_paths.Count - 1);
        }

        while (_paths.Count < _strokes.Count)
        {
            var path = BrushInk.CreatePath();
            path.Stroke = MarkerBrush;
            Children.Add(path);
            _paths.Add(path);
        }

        for (var i = 0; i < _strokes.Count; i++)
        {
            DrawStroke(i);
        }
    }

    private void Restyle()
    {
        foreach (var path in _paths)
        {
            path.Stroke = MarkerBrush;
        }
    }

    private void DrawStroke(int index)
    {
        var (width, height) = (ActualWidth, ActualHeight);
        if (width <= 0 || height <= 0)
        {
            _paths[index].Data = null;
            return;
        }

        var side = Math.Min(width, height);
        var thickness = BrushStroke.ThicknessFor(width, height, PenThicknessScale.Current);
        var count = BrushStroke.CountFor(width, height);
        var bristles = BrushStroke.Bristles(_strokes[index], IsUniform ? side : width, IsUniform ? side : height, thickness, count, index + 1);
        BrushInk.Draw(_paths[index], bristles, thickness, count);
    }
}
