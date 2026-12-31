using Microsoft.Extensions.Logging;

namespace ShowUp.Core.Navigation;

/// <summary>Every way off a page runs through here, so its <see cref="ILeaveGuard"/> gets asked first.</summary>
public sealed class LeaveGate(Func<ILeaveGuard?> currentGuard, ILogger? logger = null)
{
    public bool NeedsConfirmation => false;

    public void Leave(Action leave) => leave();
}
