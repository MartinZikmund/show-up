using ShowUp.Core.Navigation;
using ShowUp.Core.ViewModels;

namespace ShowUp.Views;

public partial class AchievementsViewBase : ViewBase<AchievementsViewModel> { }

[NavigationInfo(NavigationSection.History)]
public sealed partial class AchievementsView : AchievementsViewBase
{
    public AchievementsView() => InitializeComponent();
}
