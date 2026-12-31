using ShowUp.Core.Browsing;
using ShowUp.Core.Catalog;
using ShowUp.Core.Localization;

namespace ShowUp.Core.ViewModels;

/// <summary>Search, filters and sorting of the program catalog, kept in <see cref="CatalogBrowseState"/>.</summary>
public sealed partial class CatalogFiltersViewModel : ObservableObject
{
    private readonly IStringLocalizer _localizer;
    private readonly CatalogBrowseState _state;
    private IReadOnlyList<ProgramCardViewModel> _cards = [];
    private bool _clearing;

    public CatalogFiltersViewModel(IStringLocalizer localizer, CatalogBrowseState state)
    {
        _localizer = localizer;
        _state = state;
        Publishers = Empty("FilterPublisher");
        Types = Empty("FilterType");
        Intensities = Empty("FilterIntensity");
        Lengths = Empty("FilterLength");
        Durations = Empty("FilterDuration");
    }

    /// <summary>Something that changes the matches or their order changed.</summary>
    public event EventHandler? Changed;

    [ObservableProperty]
    public partial FilterGroupViewModel Publishers { get; private set; }

    [ObservableProperty]
    public partial FilterGroupViewModel Types { get; private set; }

    [ObservableProperty]
    public partial FilterGroupViewModel Intensities { get; private set; }

    [ObservableProperty]
    public partial FilterGroupViewModel Lengths { get; private set; }

    [ObservableProperty]
    public partial FilterGroupViewModel Durations { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<FilterChipViewModel> Chips { get; private set; } = [];

    [ObservableProperty]
    public partial string ResultText { get; private set; } = "";

    public int ActiveCount => _state.Selected.Count;

    public bool HasChips => ActiveCount > 0;

    public bool CanClear => HasChips || _state.Search.Trim().Length > 0;

    public string FiltersAutomationName =>
        HasChips ? _localizer["FiltersActiveFormat", ActiveCount].Value : _localizer["Filters"].Value;

    public string Search
    {
        get => _state.Search;
        set
        {
            if (_state.Search != value)
            {
                _state.Search = value ?? "";
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanClear));
                RaiseChanged();
            }
        }
    }

    // One flag per radio menu item; the menu unchecks the others itself.
    public bool IsSortByName
    {
        get => _state.SortKey == ProgramSortKey.Name;
        set => SortBy(ProgramSortKey.Name, value);
    }

    public bool IsSortByDuration
    {
        get => _state.SortKey == ProgramSortKey.Duration;
        set => SortBy(ProgramSortKey.Duration, value);
    }

    public bool IsSortByLength
    {
        get => _state.SortKey == ProgramSortKey.Length;
        set => SortBy(ProgramSortKey.Length, value);
    }

    public bool IsAscending
    {
        get => !_state.Descending;
        set => SortDirection(descending: false, value);
    }

    public bool IsDescending
    {
        get => _state.Descending;
        set => SortDirection(descending: true, value);
    }

    public string SortText => _localizer[$"SortBy{_state.SortKey}"].Value;

    /// <summary>An up or down arrow.</summary>
    public string SortGlyph => _state.Descending ? "\uE74B" : "\uE74A";

    public string AscendingText => _localizer[_state.SortKey == ProgramSortKey.Name ? "SortAToZ" : "SortShortestFirst"].Value;

    public string DescendingText => _localizer[_state.SortKey == ProgramSortKey.Name ? "SortZToA" : "SortLongestFirst"].Value;

    public string SortAutomationName =>
        _localizer["SortAutomationFormat", SortText, _state.Descending ? DescendingText : AscendingText].Value;

    /// <summary>Offers the values that occur among the cards, keeping what was chosen before.</summary>
    public void SetCatalog(IReadOnlyList<ProgramCardViewModel> cards)
    {
        _cards = cards;
        HashSet<FilterValue> occurring =
        [
            .. Enum.GetValues<FilterKind>().SelectMany(kind => cards
                .Select(card => ProgramQuery.ValueOf(card, kind))
                .OfType<string>()
                .Select(value => new FilterValue(kind, value))),
        ];
        _state.Selected.IntersectWith(occurring);

        Publishers = Group("FilterPublisher", FilterKind.Publisher, occurring.Where(v => v.Kind == FilterKind.Publisher).Select(v => v.Value).Order(StringComparer.CurrentCultureIgnoreCase), name => name);
        Types = Group("FilterType", FilterKind.Type, Names<ProgramType>(), name => _localizer[$"ProgramType{name}"].Value);
        Intensities = Group("FilterIntensity", FilterKind.Intensity, Names<ProgramIntensity>(), name => _localizer[$"Intensity{name}"].Value);
        Lengths = Group("FilterLength", FilterKind.Length, Names<LengthBand>(), name => _localizer[$"Length{name}"].Value);
        Durations = Group("FilterDuration", FilterKind.Duration, Names<DurationBand>(), name => _localizer[$"Duration{name}"].Value);
        RefreshChips();

        FilterGroupViewModel Group(string title, FilterKind kind, IEnumerable<string> values, Func<string, string> label) =>
            new(_localizer[title].Value, values.Select(value => new FilterValue(kind, value))
                .Where(occurring.Contains)
                .Select(value => new FilterOptionViewModel(value, label(value.Value), _state.Selected.Contains(value), Toggle))
                .ToList());
    }

    /// <summary>The matching cards in order; also updates <see cref="ResultText"/>.</summary>
    public List<ProgramCardViewModel> Apply()
    {
        var matches = ProgramQuery.Apply(_cards, _state);
        ResultText = _localizer.Format("ProgramsCount", matches.Count);
        return matches;
    }

    [RelayCommand]
    private void ClearAll()
    {
        _clearing = true;
        foreach (var option in AllOptions())
        {
            option.IsSelected = false;
        }

        _clearing = false;
        _state.Selected.Clear();
        _state.Search = "";
        OnPropertyChanged(nameof(Search));
        RefreshChips();
        RaiseChanged();
    }

    private static string[] Names<T>()
        where T : struct, Enum => Enum.GetNames<T>();

    private FilterGroupViewModel Empty(string title) => new(_localizer[title].Value, new List<FilterOptionViewModel>());

    private IEnumerable<FilterOptionViewModel> AllOptions() =>
        new[] { Publishers, Types, Intensities, Lengths, Durations }.SelectMany(g => g.Options);

    private void Toggle(FilterOptionViewModel option)
    {
        if (_clearing)
        {
            return;
        }

        if (option.IsSelected)
        {
            _state.Selected.Add(option.Value);
        }
        else
        {
            _state.Selected.Remove(option.Value);
        }

        RefreshChips();
        RaiseChanged();
    }

    // In the order of the filters, not of the clicks.
    private void RefreshChips()
    {
        Chips = AllOptions().Where(o => o.IsSelected).Select(ToChip).ToList();
        OnPropertyChanged(nameof(ActiveCount));
        OnPropertyChanged(nameof(HasChips));
        OnPropertyChanged(nameof(CanClear));
        OnPropertyChanged(nameof(FiltersAutomationName));
    }

    private FilterChipViewModel ToChip(FilterOptionViewModel option)
    {
        // "Easy" alone doesn't say what is easy.
        string label = option.Value.Kind == FilterKind.Intensity ? _localizer["IntensityFormat", option.Label].Value : option.Label;
        return new(
            label,
            _localizer["RemoveFilterFormat", label].Value,
            $"ProgramsChip_{option.Value.Kind}_{option.Value.Value}",
            new RelayCommand(() => option.IsSelected = false));
    }

    private void SortBy(ProgramSortKey key, bool isChecked)
    {
        if (isChecked && _state.SortKey != key)
        {
            _state.SortKey = key;
            OnSortChanged();
        }
    }

    private void SortDirection(bool descending, bool isChecked)
    {
        if (isChecked && _state.Descending != descending)
        {
            _state.Descending = descending;
            OnSortChanged();
        }
    }

    private void OnSortChanged()
    {
        foreach (var name in (string[])
            [
                nameof(IsSortByName), nameof(IsSortByDuration), nameof(IsSortByLength), nameof(IsAscending), nameof(IsDescending),
                nameof(SortText), nameof(SortGlyph), nameof(AscendingText), nameof(DescendingText), nameof(SortAutomationName),
            ])
        {
            OnPropertyChanged(name);
        }

        RaiseChanged();
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
