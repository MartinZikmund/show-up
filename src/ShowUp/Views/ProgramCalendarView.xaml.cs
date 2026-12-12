using System.ComponentModel;
using ShowUp.Core.Navigation;
using ShowUp.Core.ViewModels;

namespace ShowUp.Views;

public partial class ProgramCalendarViewBase : ViewBase<ProgramCalendarViewModel> { }

/// <summary>The landing page: today's panel pinned above the calendar grid, or beside it when wide.</summary>
[NavigationInfo(NavigationSection.Calendar)]
public sealed partial class ProgramCalendarView : ProgramCalendarViewBase
{
    /// <summary>Own width at which Today (400 px) and the calendar share the page; keeps calendar cells at 84 px or more.</summary>
    private const double SideBySideWidth = 1120;

    /// <summary>Share of the page the stacked panel may take before it scrolls on its own.</summary>
    private const double StackedPanelMaxShare = 0.6;

    private Window? _window;
    private bool _isWide;
    private double _height;

    public ProgramCalendarView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>The Today panel's view model; its lifecycle follows this page's.</summary>
    public TodayViewModel? TodayViewModel { get; private set; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var shell = FindWindowShell(XamlRoot?.Content);
        if (shell is not null && TodayViewModel is null)
        {
            TodayViewModel = shell.ServiceProvider.GetRequiredService<TodayViewModel>();
            TodayViewModel.ViewCreated();
        }

        Bindings.Update();
        if (TodayViewModel is { } today)
        {
            today.PropertyChanged += TodayViewModel_PropertyChanged;
            today.ViewLoaded();
        }

        _isWide = RootGrid.ActualWidth >= SideBySideWidth;
        _height = RootGrid.ActualHeight;
        UpdateLayoutState();

        _window = shell?.ServiceProvider.GetRequiredService<IWindowShellProvider>().Window;
        if (_window is not null)
        {
            _window.Activated += Window_Activated;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (TodayViewModel is { } today)
        {
            today.PropertyChanged -= TodayViewModel_PropertyChanged;
            today.ViewUnloaded();
        }

        if (_window is not null)
        {
            _window.Activated -= Window_Activated;
            _window = null;
        }
    }

    private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        _isWide = e.NewSize.Width >= SideBySideWidth;
        _height = e.NewSize.Height;
        UpdateLayoutState();
    }

    private void TodayViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TodayViewModel.HasEnrollment))
        {
            UpdateLayoutState();
        }
    }

    // No program: the calendar's empty state alone. Otherwise the panel above the grid, or beside it when wide.
    private void UpdateLayoutState()
    {
        bool showPanel = IsLoaded && TodayViewModel?.HasEnrollment == true;
        PanelFrame.Visibility = showPanel ? Visibility.Visible : Visibility.Collapsed;

        if (showPanel && _isWide)
        {
            Grid.SetRow(PanelFrame, 0);
            Grid.SetRowSpan(PanelFrame, 2);
            Grid.SetColumn(PanelFrame, 0);
            Grid.SetRow(CalendarHost, 0);
            Grid.SetRowSpan(CalendarHost, 2);
            Grid.SetColumn(CalendarHost, 1);
            PanelColumn.Width = new GridLength(400);
            PanelColumn.MinWidth = 360;
            CalendarColumn.Width = new GridLength(1, GridUnitType.Star);
            PanelScroller.MaxHeight = double.PositiveInfinity;
            PanelHost.MaxWidth = 420;
            PanelFrame.BorderThickness = new Thickness(0, 0, 1, 0);
        }
        else
        {
            Grid.SetRow(PanelFrame, 0);
            Grid.SetRowSpan(PanelFrame, 1);
            Grid.SetColumn(PanelFrame, 0);
            Grid.SetRow(CalendarHost, 1);
            Grid.SetRowSpan(CalendarHost, 1);
            Grid.SetColumn(CalendarHost, 0);
            PanelColumn.Width = new GridLength(1, GridUnitType.Star);
            PanelColumn.MinWidth = 0;
            CalendarColumn.Width = new GridLength(0);
            PanelScroller.MaxHeight = _height > 0 ? _height * StackedPanelMaxShare : double.PositiveInfinity;
            PanelHost.MaxWidth = 640;
            PanelFrame.BorderThickness = new Thickness(0, 0, 0, 1);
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
