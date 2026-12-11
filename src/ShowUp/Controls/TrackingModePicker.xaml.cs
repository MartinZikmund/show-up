using ShowUp.Core.Tracking;

namespace ShowUp.Controls;

/// <summary>Strict or lenient, each with a one-line explanation; used when starting a program and when changing it later.</summary>
public sealed partial class TrackingModePicker : UserControl
{
    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(
        nameof(Mode), typeof(TrackingMode), typeof(TrackingModePicker),
        new PropertyMetadata(TrackingMode.Lenient, (d, e) => ((TrackingModePicker)d).Options.SelectedIndex = (int)(TrackingMode)e.NewValue));

    public TrackingModePicker() => InitializeComponent();

    public TrackingMode Mode
    {
        get => (TrackingMode)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    private void Options_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Options.SelectedIndex >= 0)
        {
            Mode = (TrackingMode)Options.SelectedIndex;
        }
    }
}
