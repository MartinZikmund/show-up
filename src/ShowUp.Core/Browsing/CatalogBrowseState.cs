namespace ShowUp.Core.Browsing;

public enum FilterKind
{
    Publisher,
    Type,
    Intensity,
    Length,
    Duration,
}

/// <param name="Value">The publisher's name, or the name of an enum member; never a localized label.</param>
public readonly record struct FilterValue(FilterKind Kind, string Value);

public enum ProgramSortKey
{
    Name,
    Duration,
    Length,
}

/// <summary>How the user is looking at the catalog. Scoped, so it outlives the page within its window.</summary>
public sealed class CatalogBrowseState
{
    public string Search { get; set; } = "";

    public HashSet<FilterValue> Selected { get; } = [];

    public ProgramSortKey SortKey { get; set; }

    public bool Descending { get; set; }
}
