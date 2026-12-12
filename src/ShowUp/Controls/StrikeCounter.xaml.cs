namespace ShowUp.Controls;

/// <summary>The three strikes counter, ●●○. Screen readers get the control's name ("2 of 3 strikes"), not the dots.</summary>
public sealed partial class StrikeCounter : UserControl
{
    public static readonly DependencyProperty CountProperty = DependencyProperty.Register(
        nameof(Count), typeof(int), typeof(StrikeCounter), new PropertyMetadata(0, (d, _) => ((StrikeCounter)d).Update()));

    public StrikeCounter()
    {
        InitializeComponent();
        Update();
    }

    public int Count
    {
        get => (int)GetValue(CountProperty);
        set => SetValue(CountProperty, value);
    }

    private void Update()
    {
        First.Visibility = Count >= 1 ? Visibility.Visible : Visibility.Collapsed;
        Second.Visibility = Count >= 2 ? Visibility.Visible : Visibility.Collapsed;
        Third.Visibility = Count >= 3 ? Visibility.Visible : Visibility.Collapsed;
    }
}
