using ShowUp.Core.Navigation;

namespace ShowUp.Core.Services;

public interface INavigationService
{
    bool CanGoBack { get; }

    NavigationSection? CurrentSection { get; }

    void Initialize();

    void Navigate<TViewModel>();

    void Navigate<TViewModel>(object? parameter);

    bool GoBack();

    void ClearBackStack();

    /// <summary>True when the current page would ask before being left.</summary>
    bool NeedsLeaveConfirmation => false;

    /// <summary>Runs <paramref name="leave"/> now, or once the current page agrees to be left.</summary>
    void Leave(Action leave) => leave();
}
