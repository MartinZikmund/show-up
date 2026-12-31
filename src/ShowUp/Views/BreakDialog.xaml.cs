using System.ComponentModel;
using ShowUp.Core.ViewModels;

namespace ShowUp.Views;

public sealed partial class BreakDialog : ContentDialog
{
    private bool _syncing;

    public BreakDialog(BreakDialogViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        FromPicker.MinDate = ToPicker(viewModel.Earliest);
        FromPicker.MaxDate = ToPicker(viewModel.Latest);
        GraceText.Visibility = VisibleWhen(viewModel.ForgivesOneAWeek);
        EarlierText.Text = viewModel.EarlierText;
        EarlierText.Visibility = VisibleWhen(viewModel.EarlierText.Length > 0);
        viewModel.PropertyChanged += ViewModel_PropertyChanged;
        Unloaded += (_, _) => viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        Apply();
    }

    public BreakDialogViewModel ViewModel { get; }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e) => Apply();

    // One-way mirror of the view model into the controls; _syncing keeps the echoes from writing back.
    private void Apply()
    {
        if (_syncing)
        {
            return;
        }

        _syncing = true;
        try
        {
            IsPrimaryButtonEnabled = ViewModel.CanConfirm;
            Plan.Visibility = VisibleWhen(ViewModel.ShowsPlan);
            PepTalk.Visibility = VisibleWhen(ViewModel.ShowsPepTalk);
            FromPicker.Date = ToPicker(ViewModel.From);
            KnowsReturn.IsChecked = ViewModel.KnowsReturn;
            ReturnPicker.Visibility = VisibleWhen(ViewModel.KnowsReturn);
            ReturnPicker.MinDate = ToPicker(ViewModel.EarliestReturn);
            ReturnPicker.MaxDate = ToPicker(ViewModel.LatestReturn);
            ReturnPicker.Date = ToPicker(ViewModel.FirstDayBack);
            Word.Visibility = VisibleWhen(ViewModel.NeedsWord);
            MissedText.Text = ViewModel.MissedText;
            WordText.Text = ViewModel.WordText;
            GivesWord.IsChecked = ViewModel.GivesWord;
        }
        finally
        {
            _syncing = false;
        }
    }

    private void Reasons_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        ViewModel.Reason = Reasons.SelectedIndex switch
        {
            0 => BreakReason.Sick,
            1 => BreakReason.Away,
            2 => BreakReason.NotFeelingLikeIt,
            _ => BreakReason.None,
        };

    private void FromPicker_DateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args) =>
        Pick(args.NewDate, date => ViewModel.From = date);

    private void ReturnPicker_DateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args) =>
        Pick(args.NewDate, date => ViewModel.FirstDayBack = date);

    private void KnowsReturn_Click(object sender, RoutedEventArgs e) => ViewModel.KnowsReturn = KnowsReturn.IsChecked == true;

    private void GivesWord_Click(object sender, RoutedEventArgs e) => ViewModel.GivesWord = GivesWord.IsChecked == true;

    // Picking the selected day again clears the picker; the view model's date goes back in.
    private void Pick(DateTimeOffset? picked, Action<DateOnly> set)
    {
        if (_syncing)
        {
            return;
        }

        if (picked is { } date)
        {
            set(DateOnly.FromDateTime(date.DateTime));
        }

        Apply();
    }

    // Noon, so no daylight saving change moves it to another day
    private static DateTimeOffset ToPicker(DateOnly date) => new(date.ToDateTime(new TimeOnly(12, 0)));

    private static Visibility VisibleWhen(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
}
