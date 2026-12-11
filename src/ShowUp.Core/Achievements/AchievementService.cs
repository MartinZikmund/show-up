using System.Globalization;
using ShowUp.Core.Catalog;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Achievements;

public interface IAchievementService
{
    /// <summary>Every badge, earned or locked, for every program ever started. Free for everyone.</summary>
    Task<IReadOnlyList<AchievementState>> GetAsync();

    /// <summary>
    /// The badges this cross would earn that the history doesn't have yet. Nothing is written: ask before the cross, and only
    /// for a cross the user is making now (never a sync or a backfill).
    /// </summary>
    Task<IReadOnlyList<AchievementDefinition>> NewlyEarnedByCrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex, DateOnly on);
}

/// <summary>Reads the whole history into an <see cref="AchievementInput"/> and hands it to <see cref="AchievementCalculator"/>.</summary>
public sealed class AchievementService(IActiveEnrollmentService enrollments, ICatalogService catalog, TimeProvider time) : IAchievementService
{
    public async Task<IReadOnlyList<AchievementState>> GetAsync() =>
        AchievementCalculator.Calculate(await LoadAsync());

    public async Task<IReadOnlyList<AchievementDefinition>> NewlyEarnedByCrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex, DateOnly on)
    {
        var before = await LoadAsync();
        return AchievementCalculator.NewlyEarned(before, before.WithCross(enrollmentId, dayIndex, sessionIndex, on));
    }

    private async Task<AchievementInput> LoadAsync()
    {
        var workouts = (await catalog.GetCatalogAsync()).WorkoutsById;
        List<AchievementEnrollment> result = [];
        foreach (var record in await enrollments.GetHistoryAsync())
        {
            var days = catalog.GetTrackDays(record.Track);
            var completions = (await enrollments.GetHistoryCompletionsAsync(record.Id))
                .Where(c => c.DayIndex >= 0 && c.DayIndex < days.Count
                    && c.SessionIndex >= 0 && c.SessionIndex < days[c.DayIndex].Sessions.Count
                    && workouts.GetValueOrDefault(days[c.DayIndex].Sessions[c.SessionIndex].WorkoutId)?.Kind != WorkoutKind.Rest)
                .ToList();

            var shape = ProgressCalculator.Build(record.Track, workouts, record.Calendar, new HashSet<(int, int)>());
            result.Add(new AchievementEnrollment(record.Id, shape, completions, Weeks(record.Track), Phases(record.Track), ModeTimeline.Of(record.Enrollment)));
        }

        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        var bonuses = await enrollments.GetBonusWorkoutsAsync(DateOnly.MinValue, today);
        return new AchievementInput(result, [.. bonuses.Select(b => b.Date)], CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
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
}
