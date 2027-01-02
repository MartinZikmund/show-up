namespace ShowUp.Controls;

/// <summary>Marks in the calendar where a break was, or is: "Break 12/29 – 1/2, 5 days".</summary>
public sealed partial class BreakBand : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(BreakBand), new PropertyMetadata(""));

    public BreakBand() => InitializeComponent();

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }
}
