using System.ComponentModel;
using ShowUp.Core.Catalog;
using ShowUp.Core.ViewModels;

namespace ShowUp.Views;

public sealed partial class FinishedProgramDialog : ContentDialog
{
    private bool _syncing;

    public FinishedProgramDialog(FinishedProgramDialogViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        ProgramBox.ItemsSource = viewModel.Programs;
        StartPicker.MaxDate = ToOffset(viewModel.Today);
        EndPicker.MaxDate = ToOffset(viewModel.Today);
        viewModel.PropertyChanged += ViewModel_PropertyChanged;
        Unloaded += (_, _) => viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        Apply();
    }

    public FinishedProgramDialogViewModel ViewModel { get; }

    private static DateTimeOffset ToOffset(DateOnly date) => new(date.ToDateTime(TimeOnly.MinValue));

    private static DateOnly? ToDate(DateTimeOffset? date) => date is { } d ? DateOnly.FromDateTime(d.DateTime) : null;

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e) => Apply();

    // One-way mirror of the view model into the controls; _syncing keeps the echoes from writing back.
    private void Apply()
    {
        _syncing = true;
        try
        {
            IsPrimaryButtonEnabled = ViewModel.CanSave;
            ProgramBox.SelectedItem = ViewModel.SelectedProgram;
            if (!ReferenceEquals(TrackBox.ItemsSource, ViewModel.Tracks))
            {
                TrackBox.ItemsSource = ViewModel.Tracks;
            }

            TrackBox.SelectedItem = ViewModel.SelectedTrack;
            TrackBox.Visibility = ViewModel.ShowTrackSelector ? Visibility.Visible : Visibility.Collapsed;
            StartPicker.Date = ToOffset(ViewModel.StartDate);
            EndPicker.Date = ToOffset(ViewModel.EndDate);
            DateErrorText.Visibility = ViewModel.HasDateError ? Visibility.Visible : Visibility.Collapsed;
            SpanWarning.Message = ViewModel.SpanWarningText;
            SpanWarning.IsOpen = ViewModel.ShowSpanWarning;
        }
        finally
        {
            _syncing = false;
        }
    }

    private void ProgramBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && ProgramBox.SelectedItem is WorkoutProgram program)
        {
            ViewModel.SelectedProgram = program;
        }
    }

    private void TrackBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && TrackBox.SelectedItem is ProgramTrack track)
        {
            ViewModel.SelectedTrack = track;
        }
    }

    private void StartPicker_DateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (!_syncing)
        {
            ViewModel.SetStartDate(ToDate(args.NewDate));
            Apply();
        }
    }

    private void EndPicker_DateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (!_syncing)
        {
            ViewModel.SetEndDate(ToDate(args.NewDate));
            Apply();
        }
    }
}
