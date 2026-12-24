using Microsoft.UI.Xaml.Automation.Peers;

namespace ShowUp.Controls;

/// <summary>
/// The three strikes counter, ●●○. Give it <c>AutomationProperties.Name</c> ("2 of 3 strikes"): screen readers read that, never
/// the dots, and the visible label next to it is kept out of the tree so it isn't read twice.
/// </summary>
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

    // Read as one piece of text, its Name; the dots stay out of the tree.
    protected override AutomationPeer OnCreateAutomationPeer() => new StrikeCounterAutomationPeer(this);

    private void Update()
    {
        First.Visibility = Count >= 1 ? Visibility.Visible : Visibility.Collapsed;
        Second.Visibility = Count >= 2 ? Visibility.Visible : Visibility.Collapsed;
        Third.Visibility = Count >= 3 ? Visibility.Visible : Visibility.Collapsed;
    }

    private sealed partial class StrikeCounterAutomationPeer(StrikeCounter owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetClassNameCore() => nameof(StrikeCounter);

        protected override bool IsControlElementCore() => true;

        protected override bool IsContentElementCore() => true;
    }
}
