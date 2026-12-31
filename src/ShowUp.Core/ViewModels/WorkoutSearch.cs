using ShowUp.Core.Browsing;
using ShowUp.Core.Catalog;

namespace ShowUp.Core.ViewModels;

/// <summary>Name search over workouts (<see cref="TextSearch"/>); prefix matches first. Rest is never offered.</summary>
public sealed class WorkoutSearch
{
    public const int MaxSuggestions = 20;

    private readonly IReadOnlyList<(Workout Workout, string Folded)> _workouts;

    public WorkoutSearch(IEnumerable<Workout> workouts)
    {
        ArgumentNullException.ThrowIfNull(workouts);
        _workouts =
        [
            .. workouts
                .Where(w => w.Kind != WorkoutKind.Rest)
                .OrderBy(w => w.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(w => (w, TextSearch.Normalize(w.Name))),
        ];
    }

    public IReadOnlyList<Workout> Search(string query)
    {
        var needle = TextSearch.Normalize(query);
        if (needle.Length == 0)
        {
            return [];
        }

        return
        [
            .. _workouts
                .Where(w => TextSearch.Matches(w.Folded, needle))
                .OrderByDescending(w => w.Folded.StartsWith(needle, StringComparison.Ordinal))
                .Select(w => w.Workout)
                .Take(MaxSuggestions),
        ];
    }
}
