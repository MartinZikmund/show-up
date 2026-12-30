using ShowUp.Core.Tracking;

namespace ShowUp.Controls;

/// <summary>
/// Strict or lenient, each with a one-line explanation, and the three strikes option; used when starting a program and when
/// changing it later.
/// </summary>
public sealed partial class TrackingModePicker : UserControl
{
    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(
        nameof(Mode), typeof(TrackingMode), typeof(TrackingModePicker),
        new PropertyMetadata(TrackingMode.Lenient, (d, e) => ((TrackingModePicker)d).Options.SelectedIndex = (int)(TrackingMode)e.NewValue));

    public static readonly DependencyProperty StrikesProperty = DependencyProperty.Register(
        nameof(Strikes), typeof(bool), typeof(TrackingModePicker),
        new PropertyMetadata(false, (d, e) => ((TrackingModePicker)d).StrikesOption.IsChecked = (bool)e.NewValue));

    public static readonly DependencyProperty CanTurnOffStrikesProperty = DependencyProperty.Register(
        nameof(CanTurnOffStrikes), typeof(bool), typeof(TrackingModePicker),
        new PropertyMetadata(true, (d, _) => ((TrackingModePicker)d).UpdateStrikesLock()));

    public TrackingModePicker() => InitializeComponent();

    public TrackingMode Mode
    {
        get => (TrackingMode)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    public bool Strikes
    {
        get => (bool)GetValue(StrikesProperty);
        set => SetValue(StrikesProperty, value);
    }

    /// <summary>False once the program has a strike: three strikes then stays on, so it can't be a way out.</summary>
    public bool CanTurnOffStrikes
    {
        get => (bool)GetValue(CanTurnOffStrikesProperty);
        set => SetValue(CanTurnOffStrikesProperty, value);
    }

    /// <summary>For a dialog whose title already says it; screen readers keep the name.</summary>
    public void HideHeader()
    {
        AutomationProperties.SetName(Options, (string)Options.Header);
        Options.Header = null;
    }

    private void Options_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Options.SelectedIndex >= 0)
        {
            Mode = (TrackingMode)Options.SelectedIndex;
        }
    }

    private void StrikesOption_Changed(object sender, RoutedEventArgs e)
    {
        Strikes = StrikesOption.IsChecked == true;
        UpdateStrikesLock();
    }

    private void UpdateStrikesLock()
    {
        var locked = Strikes && !CanTurnOffStrikes;
        StrikesOption.IsEnabled = !locked;
        StrikesLockedNote.Visibility = locked ? Visibility.Visible : Visibility.Collapsed;
    }
}
