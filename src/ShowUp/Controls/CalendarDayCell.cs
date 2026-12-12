using System.ComponentModel;
using System.Globalization;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI.ViewManagement;
using Path = Microsoft.UI.Xaml.Shapes.Path;
using ShowUp.Core.ViewModels;
using ShowUp.Services.Localization;

namespace ShowUp.Controls;

public enum CalendarCellAction
{
    Cross,
    Uncross,
    LogBonus,
    Details,
}

/// <summary>
/// One day of the paper calendar. Code-driven rather than x:Bind so a recycled cell lands its marks instantly,
/// and only a change to the same day animates.
/// </summary>
[TemplatePart(Name = "PART_Content", Type = typeof(Grid))]
[TemplatePart(Name = "PART_Shake", Type = typeof(TranslateTransform))]
[TemplatePart(Name = "PART_DayNumber", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_DayNumberPlate", Type = typeof(Border))]
[TemplatePart(Name = "PART_Date", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_DatePlate", Type = typeof(Border))]
[TemplatePart(Name = "PART_Title", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Ticks", Type = typeof(StackPanel))]
[TemplatePart(Name = "PART_Bonus", Type = typeof(Border))]
[TemplatePart(Name = "PART_BonusText", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Cross", Type = typeof(MarkerCrossControl))]
[TemplatePart(Name = "PART_Today", Type = typeof(Border))]
[TemplatePart(Name = "PART_Missed", Type = typeof(Path))]
public sealed partial class CalendarDayCell : Button
{
    /// <summary>Below this width a cell shows only the day number, session ticks and the rest label.</summary>
    private const double CompactWidth = 64;

    /// <summary>Below this width the date label goes (it stays in the accessible name and tooltip), and titles take one line.</summary>
    private const double DateMinWidth = 84;

    /// <summary>With a bonus sticker the date needs more room to stay clear of the day number.</summary>
    private const double DateWithStickerMinWidth = 112;

    public static readonly DependencyProperty DayProperty = DependencyProperty.Register(
        nameof(Day), typeof(CalendarDayViewModel), typeof(CalendarDayCell),
        new PropertyMetadata(null, (d, e) => ((CalendarDayCell)d).OnDayChanged((CalendarDayViewModel?)e.OldValue, (CalendarDayViewModel?)e.NewValue)));

    private readonly MenuFlyoutItem _uncrossItem;
    private readonly MenuFlyoutItem _bonusItem;
    private readonly MenuFlyoutItem _detailsItem;
    private Grid? _content;
    private TranslateTransform? _shake;
    private TextBlock? _dayNumber;
    private Border? _dayNumberPlate;
    private TextBlock? _date;
    private Border? _datePlate;
    private TextBlock? _title;
    private StackPanel? _ticks;
    private Border? _bonus;
    private TextBlock? _bonusText;
    private MarkerCrossControl? _cross;
    private Border? _today;
    private Path? _missed;
    private Storyboard? _shakeStoryboard;
    private bool _isCompact;

    public CalendarDayCell()
    {
        _uncrossItem = MenuItem("CalendarUncross", "CalendarUncrossItem", "", CalendarCellAction.Uncross);
        _bonusItem = MenuItem("CalendarLogBonus", "CalendarLogBonusItem", "", CalendarCellAction.LogBonus);
        _detailsItem = MenuItem("CalendarDayDetails", "CalendarDayDetailsItem", "\uE946", CalendarCellAction.Details);
        MenuFlyout context = new() { Items = { _detailsItem, _uncrossItem, _bonusItem } };
        context.Opening += (_, _) =>
        {
            _uncrossItem.IsEnabled = Day?.Sessions.Any(s => s.IsDone) == true;
            _bonusItem.IsEnabled = Day is { IsFuture: false };
            _detailsItem.IsEnabled = Day is { IsFuture: false };
        };
        ContextFlyout = context;

        Click += (_, _) =>
        {
            ActionRequested?.Invoke(this, Day is { CanCross: false } ? CalendarCellAction.Details : CalendarCellAction.Cross);
        };
        SizeChanged += (_, e) => UpdateCompact(e.NewSize.Width);
        ActualThemeChanged += (_, _) => ApplyText();
    }

    public event TypedEventHandler<CalendarDayCell, CalendarCellAction>? ActionRequested;

    public CalendarDayViewModel? Day
    {
        get => (CalendarDayViewModel?)GetValue(DayProperty);
        set => SetValue(DayProperty, value);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _content = GetTemplateChild("PART_Content") as Grid;
        _shake = GetTemplateChild("PART_Shake") as TranslateTransform;
        _dayNumber = GetTemplateChild("PART_DayNumber") as TextBlock;
        _dayNumberPlate = GetTemplateChild("PART_DayNumberPlate") as Border;
        _date = GetTemplateChild("PART_Date") as TextBlock;
        _datePlate = GetTemplateChild("PART_DatePlate") as Border;
        _title = GetTemplateChild("PART_Title") as TextBlock;
        _ticks = GetTemplateChild("PART_Ticks") as StackPanel;
        _bonus = GetTemplateChild("PART_Bonus") as Border;
        _bonusText = GetTemplateChild("PART_BonusText") as TextBlock;
        _cross = GetTemplateChild("PART_Cross") as MarkerCrossControl;
        _today = GetTemplateChild("PART_Today") as Border;
        _missed = GetTemplateChild("PART_Missed") as Path;
        ApplyAll();
    }

    private MenuFlyoutItem MenuItem(string textKey, string automationId, string glyph, CalendarCellAction action)
    {
        MenuFlyoutItem item = new() { Text = Localizer.Instance[textKey], Icon = new FontIcon { Glyph = glyph } };
        AutomationProperties.SetAutomationId(item, automationId);
        item.Click += (_, _) => ActionRequested?.Invoke(this, action);
        return item;
    }

    private void OnDayChanged(CalendarDayViewModel? oldDay, CalendarDayViewModel? newDay)
    {
        if (oldDay is not null)
        {
            oldDay.PropertyChanged -= Day_PropertyChanged;
        }

        if (newDay is not null)
        {
            newDay.PropertyChanged += Day_PropertyChanged;
        }

        StopShake();
        ApplyAll();
    }

    private void Day_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender != Day)
        {
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(CalendarDayViewModel.MarkStrokes):
                ApplyStrokes(animate: Day!.AnimateMarks);
                break;
            case nameof(CalendarDayViewModel.ShakeRequested) when Day!.ShakeRequested:
                Shake();
                break;
            case nameof(CalendarDayViewModel.ShakeRequested):
                break;
            default:
                ApplyText();
                break;
        }
    }

    private void ApplyAll()
    {
        if (_cross is not null && Day is { } day)
        {
            _cross.Seed = day.Seed;
            _cross.Inks = day.Inks;
        }

        ApplyStrokes(animate: false);
        ApplyText();
    }

    private void ApplyStrokes(bool animate)
    {
        if (_cross is null)
        {
            return;
        }

        // Seed first: a seed change redraws, which would cut the stroke animation short.
        _cross.Seed = Day?.Seed ?? 0;
        _cross.Inks = Day?.Inks;
        _cross.AnimateChanges = animate;
        _cross.Strokes = Day?.MarkStrokes ?? 0;
        _cross.AnimateChanges = true;
    }

    private void ApplyText()
    {
        if (_dayNumber is null || Day is not { } day)
        {
            return;
        }

        if (_cross is not null)
        {
            _cross.Seed = day.Seed;
            _cross.Inks = day.Inks;
        }

        AutomationProperties.SetName(this, day.AutomationName);
        AutomationProperties.SetAutomationId(this, $"CalendarDay{day.DayNumber}");
        _dayNumber.Text = day.DayNumber.ToString(CultureInfo.CurrentCulture);
        _date!.Text = day.DateLabel;
        _title!.Text = day.Title;
        _today!.Visibility = day.IsToday ? Visibility.Visible : Visibility.Collapsed;
        _bonus!.Visibility = day.BonusCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        _datePlate!.Margin = new Thickness(0, 4, day.BonusCount > 0 ? 24 : -2, 0);
        _missed!.Visibility = day.IsMissed ? Visibility.Visible : Visibility.Collapsed;
        if (_dayNumberPlate is not null)
        {
            // A strike is more than missed: the day number gets a ring, never just the empty hatch.
            _dayNumberPlate.BorderThickness = new Thickness(day.IsStruck ? 2 : 0);
            _dayNumberPlate.CornerRadius = new CornerRadius(day.IsStruck ? 12 : 4);
            _dayNumberPlate.Padding = new Thickness(day.IsStruck ? 6 : 2, 0, day.IsStruck ? 6 : 2, 0);
        }

        _bonusText!.Text = day.BonusCount > 1 ? $"+{day.BonusCount}" : "+";

        // Locked and rest days read quieter; the X stays at full strength. High contrast keeps full-strength text.
        _content!.Opacity = day.IsFuture && !IsHighContrast ? 0.6 : 1;
        _title.Opacity = day.IsRestDay ? 0.7 : 1;
        UpdateTicks();
        UpdateCompact(ActualWidth);
    }

    private void UpdateCompact(double width)
    {
        if (_dayNumber is null || width <= 0)
        {
            return;
        }

        _isCompact = width < CompactWidth;
        _dayNumber.FontSize = Math.Clamp(width * 0.26, 14, 26);
        var hasSticker = Day is { BonusCount: > 0 };
        var showDate = width >= (hasSticker ? DateWithStickerMinWidth : DateMinWidth);
        var narrow = width < DateMinWidth;
        _datePlate!.Visibility = showDate ? Visibility.Visible : Visibility.Collapsed;
        ToolTipService.SetToolTip(this, showDate || Day is null ? null : Day.DateLabel);

        // Compact cells have no room for workout names, but a rest day still says so.
        var showTitle = !_isCompact || Day is { IsRestDay: true };
        _title!.Visibility = showTitle ? Visibility.Visible : Visibility.Collapsed;
        _title.MaxLines = narrow ? 1 : 2;
        _title.TextWrapping = narrow ? TextWrapping.NoWrap : TextWrapping.Wrap;

        UpdateTicks();
    }

    private void UpdateTicks()
    {
        if (_ticks is null || _cross is null || Day is not { } day)
        {
            return;
        }

        // Full cells show ticks only for 3+ session days; compact cells have no title, so any multi-session day gets them.
        var show = day.ShowsTicks || (_isCompact && day.Sessions.Count > 1);
        _ticks.Children.Clear();
        _ticks.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!show)
        {
            return;
        }

        var size = _isCompact ? 4 : 8;
        foreach (var session in day.Sessions)
        {
            _ticks.Children.Add(new Ellipse
            {
                Width = size,
                Height = size,
                Fill = session.IsDone ? _cross.MarkerBrush : null,
                Stroke = _date!.Foreground,
                StrokeThickness = session.IsDone ? 0 : 1,
            });
        }
    }

    private static readonly Lazy<AccessibilitySettings?> _accessibility = new(() =>
    {
        try
        {
            return new AccessibilitySettings();
        }
        catch
        {
            return null;
        }
    });

    private static bool IsHighContrast => _accessibility.Value?.HighContrast ?? false;

    private void Shake()
    {
        if (_shake is null)
        {
            return;
        }

        StopShake();
        DoubleAnimationUsingKeyFrames frames = new() { EnableDependentAnimation = true };
        double[] offsets = [0, -6, 6, -4, 4, -2, 0];
        for (var i = 0; i < offsets.Length; i++)
        {
            frames.KeyFrames.Add(new LinearDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(i * 50), Value = offsets[i] });
        }

        Storyboard.SetTarget(frames, _shake);
        Storyboard.SetTargetProperty(frames, nameof(TranslateTransform.X));
        _shakeStoryboard = new() { Children = { frames } };
        _shakeStoryboard.Completed += (_, _) =>
        {
            StopShake();
            if (Day is { } day)
            {
                day.ShakeRequested = false;
            }
        };
        _shakeStoryboard.Begin();
    }

    private void StopShake()
    {
        _shakeStoryboard?.Stop();
        _shakeStoryboard = null;
        if (_shake is not null)
        {
            _shake.X = 0;
        }
    }
}
