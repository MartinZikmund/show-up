using System.ComponentModel;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using ShowUp.Core.ViewModels;
using ShowUp.Services.Localization;

namespace ShowUp.Views;

public sealed partial class BreakDialog : ContentDialog
{
    private bool _syncing;

    public BreakDialog(BreakDialogViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        FromPicker.ItemsSource = viewModel.FromDays;
        GraceText.Visibility = VisibleWhen(viewModel.ForgivesOneAWeek);
        EarlierText.Text = viewModel.EarlierText;
        EarlierText.Visibility = VisibleWhen(viewModel.EarlierText.Length > 0);
        if (viewModel.IsStruckOut)
        {
            // Asks about what happened, not about what's going on
            Title = Localizer.Instance["StruckOutExcuse"];
            Reasons.Header = Localizer.Instance["StruckOutReasonHeader"];
            SickReason.Content = Localizer.Instance["StruckOutReasonSick"];
            AwayReason.Content = Localizer.Instance["StruckOutReasonAway"];
            NotFeelingLikeItReason.Content = Localizer.Instance["StruckOutReasonNotFeelingLikeIt"];
            KnowsReturn.Content = Localizer.Instance["StruckOutKnowsReturn"];
            PrimaryButtonText = Localizer.Instance["StruckOutKeep"];
            PepTalkText.Text = Localizer.Instance["StruckOutPepTalk"];
        }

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
            FromPicker.SelectedIndex = ViewModel.FromIndex;
            KnowsReturn.IsChecked = ViewModel.KnowsReturn;
            ReturnPicker.Visibility = VisibleWhen(ViewModel.KnowsReturn);
            ReturnPicker.MinDate = ToPicker(ViewModel.EarliestReturn);
            ReturnPicker.MaxDate = ToPicker(ViewModel.LatestReturn);
            ReturnPicker.Date = ToPicker(ViewModel.FirstDayBack);
            Word.Visibility = VisibleWhen(ViewModel.NeedsWord);
            MissedText.Text = ViewModel.MissedText;
            WordText.Text = ViewModel.WordText;
            GivesWord.IsChecked = ViewModel.GivesWord;
            StaysStruckOutText.Visibility = VisibleWhen(ViewModel.StaysStruckOut);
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

    private void FromPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing)
        {
            ViewModel.FromIndex = FromPicker.SelectedIndex;
        }
    }

    // Uno popups can't leave the window like WinUI's: kept inside, the calendar opens upwards instead of being cut off
    private void ReturnPicker_Loaded(object sender, RoutedEventArgs e)
    {
#if !WINDOWS
        if (VisualTreeHelper.GetChildrenCount(ReturnPicker) > 0
            && FlyoutBase.GetAttachedFlyout((FrameworkElement)VisualTreeHelper.GetChild(ReturnPicker, 0)) is { } flyout)
        {
            flyout.ShouldConstrainToRootBounds = true;
        }
#endif
    }

    // Picking the selected day again clears the picker; the view model's date goes back in.
    private void ReturnPicker_DateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (_syncing)
        {
            return;
        }

        if (args.NewDate is { } date)
        {
            ViewModel.FirstDayBack = DateOnly.FromDateTime(date.DateTime);
        }

        Apply();
    }

    private void KnowsReturn_Click(object sender, RoutedEventArgs e) => ViewModel.KnowsReturn = KnowsReturn.IsChecked == true;

    private void GivesWord_Click(object sender, RoutedEventArgs e) => ViewModel.GivesWord = GivesWord.IsChecked == true;

    // Noon, so no daylight saving change moves it to another day
    private static DateTimeOffset ToPicker(DateOnly date) => new(date.ToDateTime(new TimeOnly(12, 0)));

    private static Visibility VisibleWhen(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
}
