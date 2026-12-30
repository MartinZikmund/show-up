using ShowUp.Core.ViewModels;

namespace ShowUp.Controls;

/// <summary>
/// One program week: seven equal columns (a short last week leaves the rest empty).
/// Reuses its cells when a recycled row gets a different week.
/// </summary>
public sealed partial class CalendarWeekCells : Panel
{
    public const int Columns = 7;

    public const double Spacing = 4;

    /// <summary>Below this width the days are phone sized.</summary>
    private const double PhoneWidth = 500;

    public static readonly DependencyProperty DaysProperty = DependencyProperty.Register(
        nameof(Days), typeof(IReadOnlyList<CalendarDayViewModel>), typeof(CalendarWeekCells),
        new PropertyMetadata(null, (d, _) => ((CalendarWeekCells)d).SyncCells()));

    public static readonly DependencyProperty IsLargeProperty = DependencyProperty.Register(
        nameof(IsLarge), typeof(bool), typeof(CalendarWeekCells),
        new PropertyMetadata(false, (d, _) => ((CalendarWeekCells)d).OnIsLargeChanged()));

    public event TypedEventHandler<CalendarDayCell, CalendarCellAction>? ActionRequested;

    public IReadOnlyList<CalendarDayViewModel>? Days
    {
        get => (IReadOnlyList<CalendarDayViewModel>?)GetValue(DaysProperty);
        set => SetValue(DaysProperty, value);
    }

    /// <summary>Tall days, for a week on its own.</summary>
    public bool IsLarge
    {
        get => (bool)GetValue(IsLargeProperty);
        set => SetValue(IsLargeProperty, value);
    }

    internal static double CellWidth(double width) =>
        double.IsInfinity(width) ? 0 : Math.Max(0, (width - (Spacing * (Columns - 1))) / Columns);

    private double CellHeight(double width) => (IsLarge, width < PhoneWidth) switch
    {
        (true, false) => 152,
        (true, true) or (false, false) => 84,
        _ => 44,
    };

    protected override Size MeasureOverride(Size availableSize)
    {
        Size cell = new(CellWidth(availableSize.Width), CellHeight(availableSize.Width));
        foreach (var child in Children)
        {
            child.Measure(cell);
        }

        return new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, cell.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var width = CellWidth(finalSize.Width);
        for (var i = 0; i < Children.Count; i++)
        {
            Children[i].Arrange(new Rect(i * (width + Spacing), 0, width, CellHeight(finalSize.Width)));
        }

        return finalSize;
    }

    private void OnIsLargeChanged()
    {
        foreach (var cell in Children.OfType<CalendarDayCell>())
        {
            cell.IsLarge = IsLarge;
        }

        InvalidateMeasure();
    }

    private void SyncCells()
    {
        var days = Days ?? [];
        while (Children.Count > days.Count)
        {
            var cell = (CalendarDayCell)Children[^1];
            cell.ActionRequested -= Cell_ActionRequested;
            cell.Day = null;
            Children.RemoveAt(Children.Count - 1);
        }

        for (var i = 0; i < days.Count; i++)
        {
            if (i >= Children.Count)
            {
                CalendarDayCell cell = new() { IsLarge = IsLarge };
                cell.ActionRequested += Cell_ActionRequested;
                Children.Add(cell);
            }

            ((CalendarDayCell)Children[i]).Day = days[i];
        }
    }

    private void Cell_ActionRequested(CalendarDayCell sender, CalendarCellAction args) => ActionRequested?.Invoke(sender, args);
}
