using System.Reflection;
using Microsoft.Extensions.Logging;
using ShowUp.Core.Navigation;
using ShowUp.Core.Services;
using ShowUp.Views;
using Microsoft.UI.Xaml.Media.Animation;

#if HAS_UNO
using Windows.UI.Core;
#endif

namespace ShowUp.Services.Navigation;

public sealed class NavigationService : INavigationService
{
    private readonly IFrameProvider _frameProvider;
    private readonly Dictionary<Type, Type> _viewModelToViewMap = new();
    private readonly LeaveGate _gate;
    private bool _initialized;
    private bool _backRequestedSubscribed;

    public NavigationService(IFrameProvider frameProvider, ILogger<NavigationService> logger)
    {
        _frameProvider = frameProvider;
        _gate = new(() => (_initialized ? Frame.Content as IViewBase : null)?.ViewModel as ILeaveGuard, logger);
    }

    private Frame Frame => _frameProvider.Frame;

    public bool CanGoBack => _initialized && Frame.CanGoBack;

    public NavigationSection? CurrentSection { get; private set; }

    public bool NeedsLeaveConfirmation => _gate.NeedsConfirmation;

    public void Leave(Action leave) => _gate.Leave(leave);

    public void Initialize()
    {
        _initialized = true;
#if HAS_UNO
		Frame.Navigated += OnFrameNavigated;
		UpdateBackRequestedSubscription();
#endif
    }

    public void RegisterView(Type viewType, Type viewModelType)
        => _viewModelToViewMap[viewModelType] = viewType;

    public void Navigate<TViewModel>() => Navigate<TViewModel>(null);

    public void Navigate<TViewModel>(object? parameter)
    {
        if (!_initialized)
        {
            throw new InvalidOperationException("NavigationService not initialized. Call Initialize() first.");
        }

        if (!_viewModelToViewMap.TryGetValue(typeof(TViewModel), out var viewType))
        {
            throw new InvalidOperationException($"No view registered for ViewModel {typeof(TViewModel).Name}.");
        }

        Leave(() => Open(viewType, parameter));
    }

    private void Open(Type viewType, object? parameter)
    {
        var navInfo = GetNavigationInfo(viewType);
        if (navInfo is not null)
        {
            CurrentSection = navInfo.Section;
        }

        var transitionInfo = GetTransitionInfo(navInfo?.Transition ?? NavigationTransition.Default, isForward: true);
        Frame.Navigate(viewType, parameter, transitionInfo);

#if HAS_UNO
		UpdateBackRequestedSubscription();
#endif
    }

    public bool GoBack()
    {
        if (!CanGoBack)
        {
            return false;
        }

        // Handled even while asking, so a system back doesn't close the app.
        Leave(Back);
        return true;
    }

    private void Back()
    {
        // The stack can have changed while the question was up.
        if (!CanGoBack)
        {
            return;
        }

        var backEntry = Frame.BackStack.LastOrDefault();
        var transition = NavigationTransition.Default;

        if (backEntry is not null)
        {
            var navInfo = GetNavigationInfo(backEntry.SourcePageType);
            transition = navInfo?.Transition ?? NavigationTransition.Default;
            if (navInfo is not null)
            {
                CurrentSection = navInfo.Section;
            }
        }

        Frame.GoBack(GetTransitionInfo(transition, isForward: false));

#if HAS_UNO
		UpdateBackRequestedSubscription();
#endif
    }

    public void ClearBackStack()
    {
        Frame.BackStack.Clear();
#if HAS_UNO
		UpdateBackRequestedSubscription();
#endif
    }

    private static NavigationInfoAttribute? GetNavigationInfo(Type viewType)
    {
        var attr = viewType.GetCustomAttribute<NavigationInfoAttribute>();
        if (attr is not null)
        {
            return attr;
        }

        // Walk the inheritance chain — needed because the sealed view class
        // may inherit from an intermediate ViewBase<T> that carries the attribute.
        var baseType = viewType.BaseType;
        while (baseType is not null && baseType != typeof(Page))
        {
            attr = baseType.GetCustomAttribute<NavigationInfoAttribute>();
            if (attr is not null)
            {
                return attr;
            }

            baseType = baseType.BaseType;
        }

        return null;
    }

    private static NavigationTransitionInfo GetTransitionInfo(NavigationTransition transition, bool isForward)
    {
        return transition switch
        {
            NavigationTransition.DrillIn => new DrillInNavigationTransitionInfo(),
            NavigationTransition.Entrance => new EntranceNavigationTransitionInfo(),
            NavigationTransition.Suppress => new SuppressNavigationTransitionInfo(),
            _ => new SlideNavigationTransitionInfo
            {
                Effect = isForward
                    ? SlideNavigationTransitionEffect.FromRight
                    : SlideNavigationTransitionEffect.FromLeft,
            },
        };
    }

#if HAS_UNO
	private void OnFrameNavigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
	{
		UpdateBackRequestedSubscription();
	}

	/// <summary>
	/// Manages BackRequested subscription. On Android 16+, subscribing/unsubscribing
	/// (not just Handled) controls whether the app or system handles the back gesture.
	/// </summary>
	private void UpdateBackRequestedSubscription()
	{
		var manager = SystemNavigationManager.GetForCurrentView();
		if (Frame.CanGoBack && !_backRequestedSubscribed)
		{
			manager.BackRequested += OnBackRequested;
			_backRequestedSubscribed = true;
		}
		else if (!Frame.CanGoBack && _backRequestedSubscribed)
		{
			manager.BackRequested -= OnBackRequested;
			_backRequestedSubscribed = false;
		}
	}

	private void OnBackRequested(object? sender, BackRequestedEventArgs e)
	{
		if (GoBack())
		{
			e.Handled = true;
		}
	}
#endif
}
