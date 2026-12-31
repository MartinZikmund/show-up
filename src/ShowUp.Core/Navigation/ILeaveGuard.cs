namespace ShowUp.Core.Navigation;

/// <summary>A view model with work that leaving its page would throw away.</summary>
public interface ILeaveGuard
{
    bool HasUnsavedChanges { get; }

    /// <summary>Asks the user; false keeps them on the page.</summary>
    Task<bool> ConfirmLeaveAsync();
}
