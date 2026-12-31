using AwesomeAssertions;
using ShowUp.Core.Navigation;

namespace ShowUp.Core.Tests.Navigation;

[TestClass]
public sealed class LeaveGateTests
{
    private readonly FakeLeaveGuard _guard = new();
    private int _left;

    [TestMethod]
    public void Leave_NoGuard_LeavesAtOnce()
    {
        LeaveGate gate = new(() => null);

        gate.Leave(() => _left++);

        _left.Should().Be(1);
    }

    [TestMethod]
    public void Leave_NothingUnsaved_LeavesWithoutAsking()
    {
        _guard.HasUnsavedChanges = false;
        LeaveGate gate = new(() => _guard);

        gate.Leave(() => _left++);

        _left.Should().Be(1);
        _guard.Asked.Should().Be(0);
    }

    [TestMethod]
    [DataRow(true, 1)]
    [DataRow(false, 0)]
    public void Leave_UnsavedChanges_LeavesOnlyIfConfirmed(bool answer, int expected)
    {
        LeaveGate gate = new(() => _guard);

        gate.Leave(() => _left++);
        _left.Should().Be(0);
        _guard.Answer(answer);

        _left.Should().Be(expected);
    }

    [TestMethod]
    public void Leave_PressedTwice_AsksOnceAndLeavesOnce()
    {
        LeaveGate gate = new(() => _guard);

        gate.Leave(() => _left++);
        gate.Leave(() => _left++);
        _guard.Answer(leave: true);

        _guard.Asked.Should().Be(1);
        _left.Should().Be(1);
    }

    [TestMethod]
    public void Leave_Confirmed_NavigationInsideDoesNotAskAgain()
    {
        LeaveGate gate = new(() => _guard);
        bool needed = true;

        gate.Leave(() =>
        {
            needed = gate.NeedsConfirmation;
            gate.Leave(() => _left++);
        });
        _guard.Answer(leave: true);

        _left.Should().Be(1);
        _guard.Asked.Should().Be(1);
        needed.Should().BeFalse();
        gate.NeedsConfirmation.Should().BeTrue("the gate closes again afterwards");
    }
}
