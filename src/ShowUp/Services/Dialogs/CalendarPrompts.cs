using System.Globalization;
using ShowUp.Controls;
using ShowUp.Core.Localization;
using ShowUp.Core.Services;
using ShowUp.Core.Tracking;
using ShowUp.Core.ViewModels;
using ShowUp.Services.Localization;
using ShowUp.Views;
using Windows.Globalization.NumberFormatting;

namespace ShowUp.Services.Dialogs;

public sealed class CalendarPrompts(IDialogCoordinator dialogCoordinator, IXamlRootProvider xamlRootProvider, IStringLocalizer localizer) : ICalendarPrompts
{
    public async Task<ShiftAnswer?> AskShiftAsync(IReadOnlyList<ScheduleShift> earlier, bool canRemoveLatest)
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

        StackPanel content = new()
        {
            Spacing = 16,
            Children =
            {
                new TextBlock { Text = Localizer.Instance["ShiftDialogMessage"], TextWrapping = TextWrapping.Wrap },
                days,
            },
        };
        ContentDialog dialog = new()
        {
            Title = Localizer.Instance["CalendarShiftSchedule"],
            Content = new ScrollViewer { Content = content },
            PrimaryButtonText = Localizer.Instance["ShiftDialogConfirm"],
            CloseButtonText = Localizer.Instance["Cancel"],
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xamlRootProvider.XamlRoot,
        };

        var remove = false;
        if (earlier.Count > 0)
        {
            content.Children.Add(EarlierShifts(earlier, canRemoveLatest, () =>
            {
                remove = true;
                dialog.Hide();
            }));
        }

        // A typed 2.5 becomes 3 in the value too, not only on screen; cleared leaves Shift off until there's a count.
        days.ValueChanged += (_, args) =>
        {
            var coerced = ScheduleShift.Coerce(args.NewValue);
            if (!coerced.Equals(args.NewValue))
            {
                days.Value = coerced;
                return;
            }

            dialog.IsPrimaryButtonEnabled = ScheduleShift.DaysFrom(coerced) is not null;
        };

        var result = await dialogCoordinator.ShowAsync(dialog);
        return remove ? new ShiftAnswer(RemoveLatest: true)
            : result == ContentDialogResult.Primary && ScheduleShift.DaysFrom(ScheduleShift.Coerce(days.Value)) is { } count ? new ShiftAnswer(count)
            : null;
    }

    public async Task<BreakAnswer?> AskBreakAsync(BreakOffer offer)
    {
        BreakDialogViewModel viewModel = new(offer, localizer);
        BreakDialog dialog = new(viewModel) { XamlRoot = xamlRootProvider.XamlRoot };
        return await dialogCoordinator.ShowAsync(dialog) == ContentDialogResult.Primary ? viewModel.Answer : null;
    }

    // Newest first; only that one can go, the others count on it.
    private static StackPanel EarlierShifts(IReadOnlyList<ScheduleShift> shifts, bool canRemoveLatest, Action remove)
    {
        StackPanel list = new()
        {
            Spacing = 4,
            Children = { new TextBlock { Text = Localizer.Instance["ShiftEarlier"], Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] } },
        };
        for (var i = shifts.Count - 1; i >= 0; i--)
        {
            var format = Localizer.Instance[PluralForms.KeyFor(CultureInfo.CurrentUICulture, "ShiftEntry", shifts[i].Days)];
            TextBlock text = new()
            {
                Text = string.Format(CultureInfo.CurrentCulture, format, shifts[i].Days, shifts[i].FromDate.ToShortDayMonth()),
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
            };
            Grid row = new()
            {
                MinHeight = 32,
                ColumnSpacing = 12,
                ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } },
                Children = { text },
            };
            if (canRemoveLatest && i == shifts.Count - 1)
            {
                Button button = new() { Content = Localizer.Instance["Remove"] };
                AutomationProperties.SetAutomationId(button, "ShiftRemoveButton");
                AutomationProperties.SetName(button, $"{Localizer.Instance["Remove"]}: {text.Text}");
                button.Click += (_, _) => remove();
                Grid.SetColumn(button, 1);
                row.Children.Add(button);
            }

            list.Children.Add(row);
        }

        if (!canRemoveLatest)
        {
            list.Children.Add(new TextBlock
            {
                Text = Localizer.Instance["ShiftRemoveBlocked"],
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
                Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            });
        }

        return list;
    }

    public async Task<TrackingChoice?> AskTrackingAsync(TrackingChoice current, bool canTurnOffStrikes)
    {
        TrackingModePicker picker = new() { Mode = current.Mode, Strikes = current.Strikes, CanTurnOffStrikes = canTurnOffStrikes };
        picker.HideHeader();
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
        return result == ContentDialogResult.Primary ? new TrackingChoice(picker.Mode, picker.Strikes) : null;
    }
}
