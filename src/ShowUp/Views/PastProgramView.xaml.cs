using ShowUp.Controls;
using ShowUp.Core.Navigation;
using ShowUp.Core.ViewModels;

namespace ShowUp.Views;

public partial class PastProgramViewBase : ViewBase<PastProgramViewModel> { }

[NavigationInfo(NavigationSection.History)]
public sealed partial class PastProgramView : PastProgramViewBase
{
    public PastProgramView() => InitializeComponent();

    // Whatever was asked for, an ended program only shows the day.
    private void Cells_ActionRequested(CalendarDayCell sender, CalendarCellAction args) => ViewModel?.OpenDayCommand.Execute(sender.Day);
}
