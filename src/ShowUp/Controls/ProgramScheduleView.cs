using Microsoft.UI.Xaml.Shapes;
using ShowUp.Core.Catalog;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace ShowUp.Controls;

/// <summary>
/// A program's schedule as a small calendar: weeks across, days down. One <see cref="Path"/> per kind of day,
/// so a tile costs three elements however long the program is.
/// </summary>
public sealed partial class ProgramScheduleView : Grid
{
    private const int DaysPerWeek = 7;
    private const double CellWidth = 10;
    private const double CellHeight = 8;
    private const double Gap = 3;

    // Cells are outlines only: thick enough to overlap in the middle, which fills the cell and rounds its corners.
    private const double Outline = 5;

    private readonly Path _rest = NewPath(0.18);
    private readonly Path _recovery = NewPath(0.5);
    private readonly Path _workout = NewPath(1);
    private IReadOnlyList<ProgramDayKind> _days = [];

    public ProgramScheduleView()
    {
        IsHitTestVisible = false;
        Children.Add(_rest);
        Children.Add(_recovery);
        Children.Add(_workout);
    }

    public IReadOnlyList<ProgramDayKind> Days
    {
        get => _days;
        set
        {
            _days = value ?? [];
            Redraw();
        }
    }

    public Brush? CellBrush
    {
        get => _workout.Stroke;
        set => _workout.Stroke = _recovery.Stroke = _rest.Stroke = value;
    }

    private static Path NewPath(double opacity) => new()
    {
        Opacity = opacity,
        StrokeThickness = Outline,
        StrokeLineJoin = PenLineJoin.Round,
    };

    private void Redraw()
    {
        int weeks = (_days.Count + DaysPerWeek - 1) / DaysPerWeek;
        Width = Math.Max(0, (weeks * (CellWidth + Gap)) - Gap);
        Height = (DaysPerWeek * (CellHeight + Gap)) - Gap;
        _rest.Data = Cells(ProgramDayKind.Rest);
        _recovery.Data = Cells(ProgramDayKind.Recovery);
        _workout.Data = Cells(ProgramDayKind.Workout);
    }

    private GeometryGroup Cells(ProgramDayKind kind)
    {
        GeometryGroup group = new();
        for (int day = 0; day < _days.Count; day++)
        {
            if (_days[day] == kind)
            {
                double x = day / DaysPerWeek * (CellWidth + Gap);
                double y = day % DaysPerWeek * (CellHeight + Gap);
                group.Children.Add(new RectangleGeometry
                {
                    Rect = new Rect(x + (Outline / 2), y + (Outline / 2), CellWidth - Outline, CellHeight - Outline),
                });
            }
        }

        return group;
    }
}
