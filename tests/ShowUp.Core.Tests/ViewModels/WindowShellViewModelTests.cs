using AwesomeAssertions;
using Microsoft.Extensions.Localization;
using ShowUp.Core.Navigation;
using ShowUp.Core.Services;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class WindowShellViewModelTests
{
    [TestMethod]
    [DataRow(NavigationSection.Calendar, typeof(ProgramCalendarViewModel))]
    [DataRow(NavigationSection.Programs, typeof(ProgramsViewModel))]
    [DataRow(NavigationSection.History, typeof(HistoryViewModel))]
    [DataRow(NavigationSection.Settings, typeof(SettingsViewModel))]
    public void NavigateToSection_Section_NavigatesToMatchingViewModel(NavigationSection section, Type expectedViewModel)
    {
        FakeNavigationService navigation = new();
        WindowShellViewModel viewModel = new(navigation, new FakeStringLocalizer());

        viewModel.NavigateToSection(section);

        navigation.NavigatedViewModels.Should().Equal(expectedViewModel);
    }

    [TestMethod]
    [DataRow(NavigationSection.Calendar, "Calendar")]
    [DataRow(NavigationSection.Programs, "Programs")]
    [DataRow(NavigationSection.History, "History")]
    [DataRow(NavigationSection.Settings, "Settings")]
    public void NavigateToSection_Section_SetsLocalizedTitleAndSelection(NavigationSection section, string titleKey)
    {
        WindowShellViewModel viewModel = new(new FakeNavigationService(), new FakeStringLocalizer());

        viewModel.NavigateToSection(section);

        viewModel.Title.Should().Be($"[{titleKey}]");
        viewModel.SelectedSection.Should().Be(section);
    }

    [TestMethod]
    public void NavigateToSection_AlreadyCurrent_DoesNotNavigateAgain()
    {
        FakeNavigationService navigation = new() { CurrentSection = NavigationSection.History };
        WindowShellViewModel viewModel = new(navigation, new FakeStringLocalizer());

        viewModel.NavigateToSection(NavigationSection.History);

        navigation.NavigatedViewModels.Should().BeEmpty();
    }

    [TestMethod]
    public void NavigateToSection_AlreadyCurrentButOnSubPage_Navigates()
    {
        FakeNavigationService navigation = new() { CurrentSection = NavigationSection.Calendar, CanGoBack = true };
        WindowShellViewModel viewModel = new(navigation, new FakeStringLocalizer());

        viewModel.NavigateToSection(NavigationSection.Calendar);

        navigation.NavigatedViewModels.Should().Equal(typeof(ProgramCalendarViewModel));
    }

    [TestMethod]
    public void NavigateToSection_AnySection_ClearsBackStack()
    {
        FakeNavigationService navigation = new();
        WindowShellViewModel viewModel = new(navigation, new FakeStringLocalizer());

        viewModel.NavigateToSection(NavigationSection.Calendar);

        navigation.BackStackClearCount.Should().Be(1);
    }

    [TestMethod]
    public void NavigateToSection_BackStackCleared_NotifiesCanGoBackAfterClearing()
    {
        // The real Frame raises Navigated (and the CanGoBack sync) before the back stack is cleared.
        FakeNavigationService navigation = new() { CanGoBack = true };
        WindowShellViewModel viewModel = new(navigation, new FakeStringLocalizer());
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WindowShellViewModel.CanGoBack))
            {
                navigation.Log.Add($"CanGoBack={viewModel.CanGoBack}");
            }
        };

        viewModel.NavigateToSection(NavigationSection.History);

        navigation.Log.Should().EndWith(["ClearBackStack", "CanGoBack=False"]);
    }

    [TestMethod]
    public void SyncWithNavigation_SectionChangedOutside_UpdatesSelectionAndTitle()
    {
        FakeNavigationService navigation = new();
        WindowShellViewModel viewModel = new(navigation, new FakeStringLocalizer());
        navigation.CurrentSection = NavigationSection.Programs;

        viewModel.SyncWithNavigation();

        viewModel.SelectedSection.Should().Be(NavigationSection.Programs);
        viewModel.Title.Should().Be("[Programs]");
    }

    [TestMethod]
    public void Constructor_NoNavigation_SelectsCalendar()
    {
        WindowShellViewModel viewModel = new(new FakeNavigationService(), new FakeStringLocalizer());

        viewModel.SelectedSection.Should().Be(NavigationSection.Calendar);
    }

    private sealed class FakeNavigationService : INavigationService
    {
        public List<Type> NavigatedViewModels { get; } = [];

        public int BackStackClearCount { get; private set; }

        public List<string> Log { get; } = [];

        public bool CanGoBack { get; set; }

        public NavigationSection? CurrentSection { get; set; }

        public void Initialize() { }

        public void Navigate<TViewModel>() => NavigatedViewModels.Add(typeof(TViewModel));

        public void Navigate<TViewModel>(object? parameter) => NavigatedViewModels.Add(typeof(TViewModel));

        public bool GoBack() => false;

        public void ClearBackStack()
        {
            BackStackClearCount++;
            CanGoBack = false;
            Log.Add("ClearBackStack");
        }
    }

    private sealed class FakeStringLocalizer : IStringLocalizer
    {
        public LocalizedString this[string name] => new(name, $"[{name}]");

        public LocalizedString this[string name, params object[] arguments] => this[name];

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
