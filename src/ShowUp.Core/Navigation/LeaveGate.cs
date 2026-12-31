using Microsoft.Extensions.Logging;

namespace ShowUp.Core.Navigation;

/// <summary>Every way off a page runs through here, so its <see cref="ILeaveGuard"/> gets asked first.</summary>
public sealed class LeaveGate(Func<ILeaveGuard?> currentGuard, ILogger? logger = null)
{
    private bool _asking;
    private bool _open;

    public bool NeedsConfirmation => !_open && currentGuard() is { HasUnsavedChanges: true };

    /// <summary>Runs <paramref name="leave"/> now or after a yes; ignored while the question is up.</summary>
    public void Leave(Action leave)
    {
        if (_asking)
        {
            return;
        }

        if (!_open && currentGuard() is { HasUnsavedChanges: true } guard)
        {
            AskThenLeave(guard, leave);
        }
        else
        {
            leave();
        }
    }

    private async void AskThenLeave(ILeaveGuard guard, Action leave)
    {
        _asking = true;
        try
        {
            bool confirmed = await guard.ConfirmLeaveAsync();
            _asking = false;
            if (confirmed)
            {
                // What the leave itself navigates was already agreed to.
                _open = true;
                leave();
            }
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Leaving the page failed.");
        }
        finally
        {
            _asking = false;
            _open = false;
        }
    }
}
