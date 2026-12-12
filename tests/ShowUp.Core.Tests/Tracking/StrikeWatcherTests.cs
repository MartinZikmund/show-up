using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Messages;
using ShowUp.Core.Sync;
using ShowUp.Core.Tests.ViewModels;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Tracking;

[TestClass]
public sealed class StrikeWatcherTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero));
    private readonly WeakReferenceMessenger _messenger = new();
    private readonly RecordingEnrollmentService _enrollments = new();
    private readonly FakeSyncStatus _sync = new();
    private StrikeWatcher _watcher = null!;

    [TestInitialize]
    public void Init()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _watcher = new(_enrollments, _messenger, _time, NullLogger<StrikeWatcher>.Instance, _sync);
    }

    [TestCleanup]
    public void Cleanup() => _watcher.Dispose();

    [TestMethod]
    public async Task Start_ChecksAtOnce()
    {
        _watcher.Start();

        await WaitForChecksAsync(1);
    }

    [TestMethod]
    public async Task Noon_ChecksAgainWhateverPageIsOpen()
    {
        _watcher.Start();

        // Joins the start's check, which schedules the noon timer only after it ran: moving the clock before that would
        // schedule from the new time and skip noon.
        await _watcher.CheckAsync();
        var checks = _enrollments.StrikeOutCalls;

        _time.Advance(TimeSpan.FromHours(2) + TimeSpan.FromSeconds(1));

        await WaitForChecksAsync(checks + 1);
    }

    [TestMethod]
    public async Task TrackingChangeAndFinishedSync_Check()
    {
        _watcher.Start();
        await WaitForChecksAsync(1);

        _messenger.Send(new TrackingChangedMessage());
        await WaitForChecksAsync(2);

        _sync.Finish();
        await WaitForChecksAsync(3);
    }

    [TestMethod]
    public async Task FailingCheck_IsLoggedNotThrown()
    {
        _enrollments.StrikeOutFailure = new InvalidOperationException("Database locked.");

        var check = () => _watcher.CheckAsync();

        await check.Should().NotThrowAsync();
    }

    private async Task WaitForChecksAsync(int count)
    {
        for (int i = 0; i < 500 && _enrollments.StrikeOutCalls < count; i++)
        {
            await Task.Delay(10);
        }

        _enrollments.StrikeOutCalls.Should().BeGreaterThanOrEqualTo(count);
    }

    private sealed class FakeSyncStatus : ISyncStatus
    {
        public SyncState State { get; private set; } = SyncState.Syncing;

        public DateTimeOffset? LastSyncedAt => null;

        public event EventHandler? Changed;

        public void Finish()
        {
            State = SyncState.Idle;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public Task<bool> HasUnsyncedChangesAsync() => Task.FromResult(false);

        public Task SyncNowAsync() => Task.CompletedTask;
    }
}
