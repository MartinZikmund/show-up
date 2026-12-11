using ShowUp.Controls;
using ShowUp.Core.Tracking;
using ShowUp.Services.Localization;
using Windows.Globalization.NumberFormatting;

namespace ShowUp.Services.Dialogs;

public sealed class CalendarPrompts(IDialogCoordinator dialogCoordinator, IXamlRootProvider xamlRootProvider) : ICalendarPrompts
{
    public async Task<int?> AskShiftDaysAsync()
    {
        NumberBox days = new()
        {
            Header = Localizer.Instance["ShiftDialogDays"],
            Minimum = 1,
            Maximum = ScheduleShift.MaxDays,
            Value = 1,
            SmallChange = 1,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten,
        };
        AutomationProperties.SetAutomationId(days, "ShiftDaysNumberBox");

        // Whole days: a typed 2.5 shows as 3 instead of being rounded behind the user's back.
        days.NumberFormatter = new DecimalFormatter
        {
            FractionDigits = 0,
            IntegerDigits = 1,
            NumberRounder = new IncrementNumberRounder { Increment = 1, RoundingAlgorithm = RoundingAlgorithm.RoundHalfUp },
        };

        ContentDialog dialog = new()
        {
            Title = Localizer.Instance["CalendarShiftSchedule"],
            Content = new StackPanel
            {
                Spacing = 16,
                Children =
                {
                    new TextBlock { Text = Localizer.Instance["ShiftDialogMessage"], TextWrapping = TextWrapping.Wrap },
                    days,
                },
            },
            PrimaryButtonText = Localizer.Instance["ShiftDialogConfirm"],
            CloseButtonText = Localizer.Instance["Cancel"],
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xamlRootProvider.XamlRoot,
        };

        // Cleared, fractional or out of range: no Shift until it's a valid count.
        days.ValueChanged += (_, _) => dialog.IsPrimaryButtonEnabled = ScheduleShift.DaysFrom(days.Value) is not null;

        var result = await dialogCoordinator.ShowAsync(dialog);
        return result == ContentDialogResult.Primary ? ScheduleShift.DaysFrom(days.Value) : null;
    }

    public async Task<TrackingMode?> AskTrackingModeAsync(TrackingMode current)
    {
        TrackingModePicker picker = new() { Mode = current };
        ContentDialog dialog = new()
        {
            Title = Localizer.Instance["TrackingModeDialogTitle"],
            Content = new StackPanel
            {
                MaxWidth = 440,
                Spacing = 16,
                Children =
                {
                    picker,
                    new TextBlock
                    {
                        Text = Localizer.Instance["TrackingModeDialogNote"],
                        TextWrapping = TextWrapping.Wrap,
                        Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                    },
                },
            },
            PrimaryButtonText = Localizer.Instance["TrackingModeDialogConfirm"],
            CloseButtonText = Localizer.Instance["Cancel"],
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xamlRootProvider.XamlRoot,
        };
        AutomationProperties.SetAutomationId(dialog, "TrackingModeDialog");

        var result = await dialogCoordinator.ShowAsync(dialog);
        return result == ContentDialogResult.Primary ? picker.Mode : null;
    }
}
