using ShowUp.Core.Marking;

namespace ShowUp.Core.ViewModels;

/// <summary>One choice in a pen thickness picker.</summary>
public sealed partial class PenThicknessOption(PenThickness thickness, string name) : ObservableObject, ISwatchItem
{
    public PenThickness Thickness { get; } = thickness;

    /// <summary>Localized name; also the automation name.</summary>
    public string Name { get; } = name;

    public string AutomationId => $"PenThickness_{Thickness}";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
