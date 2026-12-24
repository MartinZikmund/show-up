using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using ShowUp.Core.Messages;
using ShowUp.Core.Sync;

namespace ShowUp.Core.Tracking;

/// <summary>
/// Runs <see cref="IActiveEnrollmentService.StrikeOutAsync"/> app-wide, whatever page is open: at start, at noon and midnight
/// (when days close), when the window comes back, after a sync and after any tracking change. One check at a time; a request
/// meanwhile runs it once more. Failures are logged, never thrown.
/// </summary>
public sealed class StrikeWatcher(
    IActiveEnrollmentService enrollments,
    IMessenger messenger,
    TimeProvider time,
    ILogger<StrikeWatcher> logger,
    ISyncStatus? sync = null) : IDisposable
{
    private readonly Lock _gate = new();
    private Task? _running;
    private bool _again;
    private ITimer? _timer;
    private bool _started;

    public void Start()
    {
        lock (_gate)
        {
            if (_started)
            {
                return;
            }

            _started = true;
        }

        messenger.Register<StrikeWatcher, TrackingChangedMessage>(this, static (r, _) => r.Request());
        messenger.Register<StrikeWatcher, DataChangedMessage>(this, static (r, _) => r.Request());
        if (sync is not null)
        {
            sync.Changed += OnSyncChanged;
        }

        Request();
    }

    /// <summary>For window activation: the app may have slept through a noon or a midnight.</summary>
    public Task CheckAsync() => Request();

    public void Dispose()
    {
        messenger.UnregisterAll(this);
        if (sync is not null)
        {
            sync.Changed -= OnSyncChanged;
        }

        _timer?.Dispose();
    }

    private void OnSyncChanged(object? sender, EventArgs e)
    {
        if (sync?.State == SyncState.Idle)
        {
            Request();
        }
    }

    private Task Request()
    {
        lock (_gate)
        {
            if (_running is not null)
            {
                _again = true;
                return _running;
            }

            _running = RunAsync();
            return _running;
        }
    }

    private async Task RunAsync()
    {
        await Task.Yield();
        while (true)
        {
            try
            {
                await enrollments.StrikeOutAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Checking three strikes failed.");
            }

            ScheduleNextBoundary();
            lock (_gate)
            {
                if (!_again)
                {
                    _running = null;
                    return;
                }

                _again = false;
            }
        }
    }

    private void ScheduleNextBoundary()
    {
        var due = TrackingRules.UntilNextBoundary(time.GetUtcNow(), time.LocalTimeZone) + TimeSpan.FromSeconds(1);
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = time.CreateTimer(_ => _ = Request(), null, due, Timeout.InfiniteTimeSpan);
        }
    }
}
