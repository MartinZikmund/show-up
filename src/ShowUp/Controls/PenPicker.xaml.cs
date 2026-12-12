using ShowUp.Core.Marking;
using ShowUp.Core.ViewModels;

namespace ShowUp.Controls;

/// <summary>Pen color and thickness swatches for the drawing dialog; both are the global settings, so Settings stays in step.</summary>
public sealed partial class PenPicker : UserControl
{
    public PenPicker()
    {
        ViewModel = App.Current.Services.GetRequiredService<PenPickerViewModel>();
        InitializeComponent();
    }

    public PenPickerViewModel ViewModel { get; }

    /// <summary>Re-reads the settings; call whenever the dialog opens.</summary>
    public void Refresh() => ViewModel.Refresh();

    /// <summary>A locked swatch row is dimmed, since the custom item template has no disabled look of its own.</summary>
    public static double LockedOpacity(bool canChange) => canChange ? 1 : 0.4;

    // A visual hint of the width: thin, medium and thick bars.
    public static double SampleHeight(PenThickness thickness) => 4 * thickness.Scale() + 1;
}
