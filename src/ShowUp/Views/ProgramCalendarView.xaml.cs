using ShowUp.Core.Marking;
using ShowUp.Core.Navigation;
using ShowUp.Core.ViewModels;

namespace ShowUp.Views;

public partial class ProgramCalendarViewBase : ViewBase<ProgramCalendarViewModel> { }

/// <summary>The landing page: today's photo and the calendar on one page.</summary>
[NavigationInfo(NavigationSection.Calendar)]
public sealed partial class ProgramCalendarView : ProgramCalendarViewBase
{
    private Window? _window;

    public ProgramCalendarView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>Today's view model; its lifecycle follows this page's.</summary>
    public TodayViewModel? TodayViewModel { get; private set; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var shell = FindWindowShell(XamlRoot?.Content);
        if (shell is not null && TodayViewModel is null)
        {
            TodayViewModel = shell.ServiceProvider.GetRequiredService<TodayViewModel>();
            TodayViewModel.ViewCreated();
            CalendarHost.SurfaceHost = shell.ServiceProvider.GetRequiredService<ICrossSurfaceHost>();
        }

        Bindings.Update();
        TodayViewModel?.ViewLoaded();

        _window = shell?.ServiceProvider.GetRequiredService<IWindowShellProvider>().Window;
        if (_window is not null)
        {
            _window.Activated += Window_Activated;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        TodayViewModel?.ViewUnloaded();

        if (_window is not null)
        {
            _window.Activated -= Window_Activated;
            _window = null;
        }
    }

    // Coming back to the app the next morning moves today on.
    private void Window_Activated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            return;
        }

        if (ViewModel is { } viewModel)
        {
            _ = viewModel.RefreshIfDateChangedAsync();
        }

        if (TodayViewModel is { } today)
        {
            _ = today.RefreshIfDateChangedAsync();
        }
    }
}
