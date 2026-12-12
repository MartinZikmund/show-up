using System.ComponentModel;
using ShowUp.Core.ViewModels;
using Windows.Globalization.NumberFormatting;

namespace ShowUp.Views;

public sealed partial class CatchUpDialog : ContentDialog
{
    private bool _syncing;

    public CatchUpDialog(CatchUpDialogViewModel viewModel, string message)
    {
        ViewModel = viewModel;
        InitializeComponent();

        MessageText.Text = message;
        DayBox.Maximum = viewModel.PastDays;
        // Whole days: a typed 2.5 shows as 3 instead of being rounded behind the user's back.
        DayBox.NumberFormatter = new DecimalFormatter
        {
            FractionDigits = 0,
            IntegerDigits = 1,
            NumberRounder = new IncrementNumberRounder { Increment = 1, RoundingAlgorithm = RoundingAlgorithm.RoundHalfUp },
        };
        viewModel.PropertyChanged += ViewModel_PropertyChanged;
        Unloaded += (_, _) => viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        Apply();
    }

    public CatchUpDialogViewModel ViewModel { get; }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e) => Apply();

    // One-way mirror of the view model into the controls; _syncing keeps the echoes from writing back.
    private void Apply()
    {
        _syncing = true;
        try
        {
            IsPrimaryButtonEnabled = ViewModel.CanConfirm;
            AllOption.IsChecked = ViewModel.Choice == CatchUpChoice.All;
            UpToOption.IsChecked = ViewModel.Choice == CatchUpChoice.UpTo;
            NoneOption.IsChecked = ViewModel.Choice == CatchUpChoice.None;
            DayBox.Value = ViewModel.UpToDay;
        }
        finally
        {
            _syncing = false;
        }
    }

    private void Option_Checked(object sender, RoutedEventArgs e)
    {
        if (!_syncing)
        {
            ViewModel.Choice = sender == AllOption ? CatchUpChoice.All : sender == UpToOption ? CatchUpChoice.UpTo : CatchUpChoice.None;
        }
    }

    private void DayBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_syncing)
        {
            ViewModel.UpToDay = args.NewValue;
        }
    }
}
