using ShowUp.Core.Catalog;
using ShowUp.Core.Storage;

namespace ShowUp.Core.Tracking;

/// <summary>The one number a session is remembered by, such as a Max Out time.</summary>
public sealed record HeadlineResult(int DayIndex, int SessionIndex, string WorkoutId, MetricUnit Unit, MetricValue Value);

/// <summary>Only workouts that log exactly one number have a headline; which of a Fit Test's eight would it be?</summary>
public static class HeadlineResults
{
    public static IReadOnlyList<HeadlineResult> From(IEnumerable<MetricEntryEntity> entries, IReadOnlyList<ScheduleDay> days, IReadOnlyDictionary<string, Workout> workouts)
    {
        List<HeadlineResult> results = [];
        foreach (var entry in entries)
        {
            // An entry can outlive its place in the schedule after a catalog change
            if (entry is { DayIndex: { } day, SessionIndex: { } session, Value: not null }
                && day < days.Count
                && session < days[day].Sessions.Count
                && days[day].Sessions[session].WorkoutId == entry.WorkoutId
                && workouts.GetValueOrDefault(entry.WorkoutId)?.Metrics is [{ Unit: not MetricUnit.Text } metric]
                && metric.Id == entry.MetricId)
            {
                results.Add(new(day, session, entry.WorkoutId, metric.Unit, MetricValue.Of(entry)));
            }
        }

        return results;
    }

    /// <summary>What the same workout gave the last time before <paramref name="dayIndex"/>.</summary>
    public static HeadlineResult? LastBefore(IReadOnlyList<HeadlineResult> results, string workoutId, int dayIndex) =>
        results.Where(r => r.WorkoutId == workoutId && r.DayIndex < dayIndex).OrderByDescending(r => r.DayIndex).FirstOrDefault();
}
