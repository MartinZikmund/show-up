using ShowUp.Core.Browsing;

namespace ShowUp.Core.ViewModels;

/// <summary>One checkbox of a filter.</summary>
public sealed partial class FilterOptionViewModel : ObservableObject
{
    private readonly Action<FilterOptionViewModel> _toggled;

    public FilterOptionViewModel(FilterValue value, string label, bool isSelected, Action<FilterOptionViewModel> toggled)
    {
        Value = value;
        Label = label;
        IsSelected = isSelected;
        _toggled = toggled;
    }

    public FilterValue Value { get; }

    public string Label { get; }

    public string AutomationId => $"ProgramsFilter_{Value.Kind}_{Value.Value}";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    partial void OnIsSelectedChanged(bool value) => _toggled?.Invoke(this);
}

public sealed record FilterGroupViewModel(string Title, IReadOnlyList<FilterOptionViewModel> Options)
{
    public bool HasOptions => Options.Count > 0;
}

/// <summary>An active filter, shown above the grid until it is removed.</summary>
public sealed partial record FilterChipViewModel(string Label, string AutomationName, string AutomationId, IRelayCommand RemoveCommand);
