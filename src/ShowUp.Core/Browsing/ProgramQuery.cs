using ShowUp.Core.Catalog;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Browsing;

/// <summary>Which cards match, and in what order.</summary>
public static class ProgramQuery
{
    public static List<ProgramCardViewModel> Apply(IEnumerable<ProgramCardViewModel> cards, CatalogBrowseState state)
    {
        string search = state.Search.Trim();
        var filters = state.Selected.GroupBy(v => v.Kind).ToList();
        var matches = cards.Where(card =>
            (search.Length == 0 || Contains(card.Name, search) || Contains(card.Publisher, search) || Contains(card.Family, search))
            && filters.All(filter => ValueOf(card, filter.Key) is { } value && filter.Contains(new(filter.Key, value))));

        return [.. Sort(matches, state)];
    }

    /// <summary>What the card is in a filter; null when it can't match one.</summary>
    public static string? ValueOf(ProgramCardViewModel card, FilterKind kind) => kind switch
    {
        FilterKind.Publisher => card.Publisher.Length == 0 ? null : card.Publisher,
        FilterKind.Type => card.Type.ToString(),
        FilterKind.Intensity => card.HasIntensity ? ((ProgramIntensity)card.IntensityLevel).ToString() : null,
        FilterKind.Length => card.AverageMinutes is { } minutes ? ProgramBands.Length(minutes).ToString() : null,
        FilterKind.Duration => ProgramBands.Duration(card.TotalDays).ToString(),
        _ => null,
    };

    private static IEnumerable<ProgramCardViewModel> Sort(IEnumerable<ProgramCardViewModel> cards, CatalogBrowseState state)
    {
        var names = StringComparer.CurrentCultureIgnoreCase;
        if (state.SortKey == ProgramSortKey.Name)
        {
            return state.Descending ? cards.OrderByDescending(c => c.Name, names) : cards.OrderBy(c => c.Name, names);
        }

        Func<ProgramCardViewModel, int?> number = state.SortKey == ProgramSortKey.Duration ? c => c.TotalDays : c => c.AverageMinutes;
        var knownFirst = cards.OrderBy(c => number(c) is null);
        var sorted = state.Descending ? knownFirst.ThenByDescending(number) : knownFirst.ThenBy(number);
        return sorted.ThenBy(c => c.Name, names);
    }

    private static bool Contains(string text, string search) => text.Contains(search, StringComparison.CurrentCultureIgnoreCase);
}
