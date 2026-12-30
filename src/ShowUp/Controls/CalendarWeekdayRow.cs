namespace ShowUp.Controls;

/// <summary>Weekday names above the days, in the same seven columns as <see cref="CalendarWeekCells"/>.</summary>
public sealed partial class CalendarWeekdayRow : Panel
{
    public static readonly DependencyProperty LabelsProperty = DependencyProperty.Register(
        nameof(Labels), typeof(IReadOnlyList<string>), typeof(CalendarWeekdayRow),
        new PropertyMetadata(null, (d, _) => ((CalendarWeekdayRow)d).SyncLabels()));

    public IReadOnlyList<string>? Labels
    {
        get => (IReadOnlyList<string>?)GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = CalendarWeekCells.CellWidth(availableSize.Width);
        double height = 0;
        foreach (var child in Children)
        {
            child.Measure(new Size(width, availableSize.Height));
            height = Math.Max(height, child.DesiredSize.Height);
        }

        return new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var width = CalendarWeekCells.CellWidth(finalSize.Width);
        for (var i = 0; i < Children.Count; i++)
        {
            Children[i].Arrange(new Rect(i * (width + CalendarWeekCells.Spacing), 0, width, finalSize.Height));
        }

        return finalSize;
    }

    // Every day already says its date to a screen reader
    private void SyncLabels()
    {
        Children.Clear();
        foreach (var label in Labels ?? [])
        {
            TextBlock text = new()
            {
                Text = label,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.Clip,
                Style = (Style)Application.Current.Resources["CalendarDayDateTextBlockStyle"],
            };
            AutomationProperties.SetAccessibilityView(text, AccessibilityView.Raw);
            Children.Add(text);
        }
    }
}
