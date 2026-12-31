using ShowUp.Core.Catalog;
using ShowUp.Core.Navigation;
using ShowUp.Core.ViewModels;

namespace ShowUp.Views;

public partial class HistoryViewBase : ViewBase<HistoryViewModel> { }

[NavigationInfo(NavigationSection.History)]
public sealed partial class HistoryView : HistoryViewBase
{
    public HistoryView() => InitializeComponent();

    public static Brush AccentBrush(string accentColor) => new SolidColorBrush(ProgramPalette.Parse(accentColor));

    private void Calendar_Click(object sender, RoutedEventArgs e) =>
        ViewModel.OpenCalendarCommand.Execute(((FrameworkElement)sender).Tag as HistoryProgramViewModel);

    private void OpenPast_Click(object sender, RoutedEventArgs e) =>
        ViewModel.OpenPastCommand.Execute(((FrameworkElement)sender).Tag as HistoryProgramViewModel);

    private void Remove_Click(object sender, RoutedEventArgs e) =>
        ViewModel.RemoveCommand.Execute(((FrameworkElement)sender).Tag as HistoryProgramViewModel);

    private void Results_Click(object sender, RoutedEventArgs e) =>
        ViewModel.OpenResultsCommand.Execute(((FrameworkElement)sender).Tag as HistoryProgramViewModel);
}
