using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls.Primitives;
using ShowUp.Core.Navigation;
using ShowUp.Core.ViewModels;

namespace ShowUp.Views;

public partial class ProgramsViewBase : ViewBase<ProgramsViewModel> { }

[NavigationInfo(NavigationSection.Programs)]
public sealed partial class ProgramsView : ProgramsViewBase
{
    public ProgramsView() => InitializeComponent();

    public static Visibility Not(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    private void Card_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ProgramCardViewModel card })
        {
            ViewModel?.OpenCommand.Execute(card);
        }
    }

    // Side by side where there's room, one column (scrolling) on a phone.
    private void FiltersFlyout_Opening(object? sender, object e) =>
        FilterColumns.Orientation = XamlRoot?.Size.Width >= 640 ? Orientation.Horizontal : Orientation.Vertical;

    // LiveSetting alone announces nothing: the region has to raise LiveRegionChanged itself.
    private void ResultCount_Loaded(object sender, RoutedEventArgs e)
    {
        ResultCount.Loaded -= ResultCount_Loaded;
        ResultCount.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) =>
            (FrameworkElementAutomationPeer.FromElement(ResultCount) ?? FrameworkElementAutomationPeer.CreatePeerForElement(ResultCount))
                ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged));
    }

    // The pressed button goes away, so focus moves to the chip that takes its place.
    private void Chip_Click(object sender, RoutedEventArgs e)
    {
        var button = (ButtonBase)sender;
        if (ViewModel is { } viewModel && button.Tag is FilterChipViewModel chip)
        {
            int index = viewModel.Filters.Chips.ToList().IndexOf(chip);
            Refocus(button.FocusState, () =>
            {
                if (viewModel.Filters.Chips.Count == 0)
                {
                    return FiltersButton;
                }

                FilterChips.UpdateLayout(); // the new chips have no visual tree yet
                return FilterChips.ContainerFromIndex(Math.Min(index, viewModel.Filters.Chips.Count - 1)) is { } container
                    ? FocusManager.FindFirstFocusableElement(container) as Control
                    : null;
            });
        }
    }

    private void ClearFilters_Click(object sender, RoutedEventArgs e) =>
        Refocus(((ButtonBase)sender).FocusState, () => FiltersButton);

    // Once the list has been rebuilt; keeps the focus rectangle for keyboard users only.
    private void Refocus(FocusState state, Func<Control?> target) =>
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            target()?.Focus(state == FocusState.Unfocused ? FocusState.Programmatic : state));
}
