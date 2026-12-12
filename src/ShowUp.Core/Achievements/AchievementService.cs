using System.Globalization;
using CommunityToolkit.Mvvm.Messaging;
using ShowUp.Core.Catalog;
using ShowUp.Core.Messages;
using ShowUp.Core.Storage;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Achievements;

public interface IAchievementService
{
    /// <summary>Every badge, earned or locked, for every program ever started. Free for everyone.</summary>
    Task<IReadOnlyList<AchievementState>> GetAsync();

    /// <summary>
    /// The badges this cross would earn that the history doesn't have yet. Nothing is written: ask before the cross, and only
    /// for a cross the user is making now (never a sync or a backfill). A rest session earns nothing.
    /// </summary>
    Task<IReadOnlyList<AchievementDefinition>> NewlyEarnedByCrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex, DateOnly on);
}

/// <summary>
/// Reads the whole history into an <see cref="AchievementInput"/> and hands it to <see cref="AchievementCalculator"/>, off the UI
/// thread. The history and what it has earned are kept until tracking or data changes, so a cross costs one calculation, not two.
/// </summary>
public sealed class AchievementService : IAchievementService
{
    private readonly IActiveEnrollmentService _enrollments;
    private readonly ICatalogService _catalog;
    private readonly TimeProvider _time;
    private readonly object _gate = new();
    private Task<Snapshot>? _snapshot;

    public AchievementService(IActiveEnrollmentService enrollments, ICatalogService catalog, TimeProvider time, IMessenger messenger)
    {
        _enrollments = enrollments;
        _catalog = catalog;
        _time = time;
        messenger.Register<AchievementService, TrackingChangedMessage>(this, static (r, _) => r.Invalidate());
        messenger.Register<AchievementService, DataChangedMessage>(this, static (r, _) => r.Invalidate());
    }

    public async Task<IReadOnlyList<AchievementState>> GetAsync()
    {
        var snapshot = await SnapshotAsync();
        return await Task.Run(() => AchievementCalculator.Calculate(snapshot.Input));
    }

    public async Task<IReadOnlyList<AchievementDefinition>> NewlyEarnedByCrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex, DateOnly on)
    {
        var snapshot = await SnapshotAsync();
        var after = snapshot.Input.WithCross(enrollmentId, dayIndex, sessionIndex, on, _time.GetUtcNow());
        return await Task.Run(() => AchievementCalculator.NewlyEarned(snapshot.Earned, after));
    }

    private void Invalidate()
    {
        lock (_gate)
        {
            _snapshot = null;
        }
    }

    private Task<Snapshot> SnapshotAsync()
    {
        lock (_gate)
        {
            return _snapshot ??= LoadAsync();
        }
    }

    private async Task<Snapshot> LoadAsync()
    {
        try
        {
            var input = await ReadAsync();
            return new Snapshot(input, await Task.Run(() => AchievementCalculator.EarnedIds(input)));
        }
        catch
        {
            Invalidate();
            throw;
        }
    }

    private async Task<AchievementInput> ReadAsync()
    {
        var workouts = (await _catalog.GetCatalogAsync()).WorkoutsById;
        List<AchievementEnrollment> result = [];
        foreach (var record in await _enrollments.GetHistoryAsync())
        {
            var days = _catalog.GetTrackDays(record.Track);
            HashSet<(int, int)> rest = [];
            for (int d = 0; d < days.Count; d++)
            {
                for (int s = 0; s < days[d].Sessions.Count; s++)
                {
                    if (workouts.GetValueOrDefault(days[d].Sessions[s].WorkoutId)?.Kind == WorkoutKind.Rest)
                    {
                        rest.Add((d, s));
                    }
                }
            }

            var shape = ProgressCalculator.Build(record.Track, workouts, record.Calendar, new HashSet<(int, int)>());
            AchievementEnrollment enrollment = new(
                record.Id,
                shape,
                await _enrollments.GetHistoryCompletionsAsync(record.Id),
                Weeks(record.Track),
                Phases(record.Track),
                ModeTimeline.Of(record.Enrollment),
                rest,
                record.Enrollment.EndReason == EnrollmentEndReason.Failed,
                record.Enrollment.WeekStart);
            result.Add(enrollment with { Completions = [.. enrollment.Completions.Where(c => enrollment.Counts(c.DayIndex, c.SessionIndex))] });
        }

        var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        var bonuses = await _enrollments.GetBonusWorkoutsAsync(DateOnly.MinValue, today);
        return new AchievementInput(result, [.. bonuses.Select(b => b.Date)], CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek, _time.LocalTimeZone);
    }

    private static List<DaySpan> Weeks(ProgramTrack track)
    {
        List<DaySpan> weeks = [];
        int start = 0;
        foreach (var week in track.Phases.SelectMany(p => p.Weeks))
        {
            weeks.Add(new(start, start + week.Days.Count));
            start += week.Days.Count;
        }

        return weeks;
    }

    private static List<DaySpan> Phases(ProgramTrack track)
    {
        if (track.Phases.Count < 2)
        {
            return [];
        }

        List<DaySpan> phases = [];
        int start = 0;
        foreach (var phase in track.Phases)
        {
            int length = phase.Weeks.Sum(w => w.Days.Count);
            phases.Add(new(start, start + length));
            start += length;
        }

        return phases;
    }

    private sealed record Snapshot(AchievementInput Input, IReadOnlySet<AchievementId> Earned);
}
