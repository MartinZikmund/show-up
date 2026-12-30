using System.ComponentModel;
using System.Globalization;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI.ViewManagement;
using ShowUp.Core.Marking;
using ShowUp.Core.ViewModels;
using ShowUp.Services.Localization;
using ShowUp.Services.Marking;

namespace ShowUp.Controls;

public enum CalendarCellAction
{
    Cross,
    Uncross,
    LogBonus,
    Details,
}

/// <summary>
/// One day of the calendar: a card until it is crossed, then painted in the program's colour. Code-driven rather than x:Bind so a recycled cell lands its marks instantly,
/// and only a change to the same day animates.
/// </summary>
[TemplatePart(Name = "PART_Content", Type = typeof(Grid))]
[TemplatePart(Name = "PART_Shake", Type = typeof(TranslateTransform))]
[TemplatePart(Name = "PART_DayNumber", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_StrikeRing", Type = typeof(Border))]
[TemplatePart(Name = "PART_Date", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Title", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Ticks", Type = typeof(StackPanel))]
[TemplatePart(Name = "PART_Bonus", Type = typeof(Border))]
[TemplatePart(Name = "PART_BonusText", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Cross", Type = typeof(MarkerCrossControl))]
[TemplatePart(Name = "PART_Today", Type = typeof(Border))]
[TemplatePart(Name = "PART_Missed", Type = typeof(Rectangle))]
[TemplatePart(Name = "PART_FillHover", Type = typeof(Rectangle))]
[TemplatePart(Name = "PART_Result", Type = typeof(Border))]
[TemplatePart(Name = "PART_ResultText", Type = typeof(TextBlock))]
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
    private Border? _strikeRing;
    private TextBlock? _date;
    private TextBlock? _title;
    private StackPanel? _ticks;
    private Border? _bonus;
    private TextBlock? _bonusText;
    private MarkerCrossControl? _cross;
    private Border? _today;
    private Rectangle? _missed;
    private Rectangle? _fillHover;
    private Border? _result;
    private TextBlock? _resultText;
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
        SizeChanged += (_, e) => UpdateSize(e.NewSize.Width, e.NewSize.Height);
        ActualThemeChanged += (_, _) => ApplyText();
        Loaded += (_, _) =>
        {
            MarkerInk.Changed += OnMarkerInkChanged;
            ApplyText();
        };
        Unloaded += (_, _) => MarkerInk.Changed -= OnMarkerInkChanged;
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
        _strikeRing = GetTemplateChild("PART_StrikeRing") as Border;
        _date = GetTemplateChild("PART_Date") as TextBlock;
        _title = GetTemplateChild("PART_Title") as TextBlock;
        _ticks = GetTemplateChild("PART_Ticks") as StackPanel;
        _bonus = GetTemplateChild("PART_Bonus") as Border;
        _bonusText = GetTemplateChild("PART_BonusText") as TextBlock;
        _cross = GetTemplateChild("PART_Cross") as MarkerCrossControl;
        _today = GetTemplateChild("PART_Today") as Border;
        _missed = GetTemplateChild("PART_Missed") as Rectangle;
        _fillHover = GetTemplateChild("PART_FillHover") as Rectangle;
        _result = GetTemplateChild("PART_Result") as Border;
        _resultText = GetTemplateChild("PART_ResultText") as TextBlock;
        ApplyAll();
    }

    private void OnMarkerInkChanged(object? sender, EventArgs e) => ApplyText();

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
        _title!.Text = day.Caption;
        _today!.Visibility = Visible(day.IsToday);
        _bonus!.Visibility = Visible(day.BonusCount > 0);
        _date.Margin = new Thickness(0, 4, day.BonusCount > 0 ? 24 : 0, 0);
        _missed!.Visibility = Visible(day.IsMissed);
        _result!.Visibility = Visible(day.ResultText.Length > 0);
        _resultText!.Text = day.ResultText;

        // A strike is more than missed: the day number gets a ring, never just the empty outline.
        _strikeRing!.BorderThickness = new Thickness(day.IsStruck ? 2 : 0);
        _strikeRing.CornerRadius = new CornerRadius(day.IsStruck ? 12 : 0);
        _strikeRing.Padding = new Thickness(day.IsStruck ? 6 : 0, 0, day.IsStruck ? 6 : 0, 0);

        _bonusText!.Text = day.BonusCount > 1 ? $"+{day.BonusCount}" : "+";

        // Locked and rest days read quieter; the X stays at full strength. High contrast keeps full-strength text.
        _content!.Opacity = day.IsFuture && !IsHighContrast ? 0.6 : 1;
        _title.Opacity = day.IsRestDay && !IsHighContrast ? 0.7 : 1;
        ApplyColors(day);
        UpdateTicks();
        UpdateSize(ActualWidth, ActualHeight);
    }

    private static Visibility Visible(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    // High contrast never fills: the card, the system colours and the X say it.
    private void ApplyColors(CalendarDayViewModel day)
    {
        var ink = DayInk.For(MarkerInk.Current, day.AccentColor, ActualTheme == ElementTheme.Dark);
        if (day.IsComplete && !IsHighContrast && HasMarks(day) && ink is { Fill: { } fill, Text: { } text })
        {
            SolidColorBrush textBrush = new(text), fillBrush = new(fill);
            _fillHover!.Fill = textBrush;
            _fillHover.Visibility = Visibility.Visible;
            _result!.Background = fillBrush;
            Background = fillBrush;
            BorderBrush = fillBrush;
            _cross!.MarkerBrush = new SolidColorBrush(ink.Ink);
            _today!.BorderBrush = textBrush;
            _strikeRing!.BorderBrush = textBrush;
            foreach (var block in TextBlocks)
            {
                block.Foreground = textBrush;
            }

            return;
        }

        // Their styles hold the normal colours, so clearing brings those back and keeps them following the theme
        _fillHover!.Visibility = Visibility.Collapsed;
        ClearValue(BackgroundProperty);
        _result!.ClearValue(Border.BackgroundProperty);
        if (day.IsMissed)
        {
            // Its own dashed outline replaces the card's
            BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        }
        else
        {
            ClearValue(BorderBrushProperty);
        }

        _cross!.ClearValue(MarkerCrossControl.MarkerBrushProperty);
        _today!.ClearValue(Border.BorderBrushProperty);
        _strikeRing!.ClearValue(Border.BorderBrushProperty);
        foreach (var block in TextBlocks)
        {
            block.ClearValue(TextBlock.ForegroundProperty);
        }
    }

    private IEnumerable<TextBlock> TextBlocks => [_dayNumber!, _date!, _title!, _resultText!];

    private static bool HasMarks(CalendarDayViewModel day) => day.MarkStrokes > 0 || day.Inks.Count > 0;

    private void UpdateSize(double width, double height)
    {
        if (_dayNumber is null || Day is not { } day || width <= 0)
        {
            return;
        }

        _isCompact = width < CompactWidth;
        var hasMarks = HasMarks(day);
        var narrow = width < DateMinWidth;
        _cross!.Width = _cross.Height = Math.Min(width, height) * (_isCompact ? 0.86 : 0.74);

        // Compact cells have room for the number or the X, not both
        _dayNumber.Visibility = Visible(!_isCompact || !hasMarks);
        _dayNumber.FontSize = Math.Clamp(width * 0.26, 14, hasMarks ? 20 : 26);

        var showDate = width >= (day.BonusCount > 0 ? DateWithStickerMinWidth : DateMinWidth);
        _date!.Visibility = Visible(showDate);

        // Compact cells have no room for workout names, but a rest day still says so. A done day is its X.
        var showTitle = !(day.IsComplete && hasMarks) && (!_isCompact || day.IsRestDay);
        _title!.Visibility = Visible(showTitle);
        _title.MaxLines = narrow ? 1 : 2;
        _title.TextWrapping = narrow ? TextWrapping.NoWrap : TextWrapping.Wrap;
        _result!.Visibility = Visible(day.ResultText.Length > 0 && !_isCompact);

        string[] hidden = [.. showTitle && !day.IsMissed ? (string[])[] : [day.Title], .. showDate ? (string[])[] : [day.DateLabel]];
        ToolTipService.SetToolTip(this, hidden.Length > 0 ? string.Join(", ", hidden) : null);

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
