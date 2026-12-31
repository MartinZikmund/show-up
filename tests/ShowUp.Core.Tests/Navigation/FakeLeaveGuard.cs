using ShowUp.Core.Navigation;

namespace ShowUp.Core.Tests.Navigation;

internal sealed class FakeLeaveGuard : ILeaveGuard
{
    private TaskCompletionSource<bool> _answer = new();

    public bool HasUnsavedChanges { get; set; } = true;

    public int Asked { get; private set; }

    public Task<bool> ConfirmLeaveAsync()
    {
        Asked++;
        _answer = new();
        return _answer.Task;
    }

    public void Answer(bool leave) => _answer.SetResult(leave);
}
