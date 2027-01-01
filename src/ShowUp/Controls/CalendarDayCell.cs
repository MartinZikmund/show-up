using System.ComponentModel;
using System.Globalization;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using Windows.UI.ViewManagement;
using ShowUp.Core.Catalog;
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

    /// <summary>From this height a compact cell shows its number and the X.</summary>
    private const double TallHeight = 80;

    /// <summary>What the date label takes at the right edge, padding included.</summary>
    private const double DateWidth = 56;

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
    private Flyout? _lockFlyout;
    private bool _isCompact;
    private bool _isLarge;

    public CalendarDayCell()
    {
        _uncrossItem = MenuItem("CalendarUncross", "CalendarUncrossItem", "", CalendarCellAction.Uncross);
        _bonusItem = MenuItem("CalendarLogBonus", "CalendarLogBonusItem", "", CalendarCellAction.LogBonus);
        _detailsItem = MenuItem("CalendarDayDetails", "CalendarDayDetailsItem", "\uE946", CalendarCellAction.Details);
        MenuFlyout context = new() { Items = { _detailsItem, _uncrossItem, _bonusItem } };
        context.Opening += (_, _) =>
        {
            var ended = Day is { IsEnded: true };
            _uncrossItem.Visibility = _bonusItem.Visibility = Visible(!ended);
            _uncrossItem.IsEnabled = Day?.Sessions.Any(s => s.IsDone) == true;
            _bonusItem.IsEnabled = Day is { IsFuture: false };
            _detailsItem.IsEnabled = ended || Day is { IsFuture: false };
        };
        ContextFlyout = context;

        Click += (_, _) =>
        {
            ActionRequested?.Invoke(this, Day is { CanCross: false } or { IsEnded: true } ? CalendarCellAction.Details : CalendarCellAction.Cross);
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

    /// <summary>Keeps the marks the day had, until its new cross has flown in from the photo.</summary>
    internal bool HoldsMarks
    {
        get;
        set
        {
            field = value;
            if (!value)
            {
                ApplyAll();
            }
        }
    }

    /// <summary>The day has marks this cell doesn't show yet.</summary>
    internal bool HasNewMarks => HoldsMarks && Day is { } day && _cross is not null
        && (day.MarkStrokes != _cross.Strokes || day.Inks.Count != (_cross.Inks?.Count ?? 0));

    /// <summary>What the day will be painted with: the program's colour, or the marker the user picked.</summary>
    internal Color InkColor => IsHighContrast || Day is not { } day ? Microsoft.UI.Colors.White
        : DayInk.For(MarkerInk.Current, day.AccentColor, ActualTheme == ElementTheme.Dark) is var ink && ink.Fill is { } fill ? fill : ink.Ink;

    /// <summary>A tall day, for the Week view.</summary>
    public bool IsLarge
    {
        get => _isLarge;
        set
        {
            _isLarge = value;
            ApplyText();
        }
    }

    /// <summary>A small mark for a crossed day: the program's colour, deep enough to see on a light page; the system highlight in high contrast.</summary>
    public static Brush FillBrush(string accentColor, bool isFrozen) => IsHighContrast
        ? (Brush)Application.Current.Resources["SystemColorHighlightColorBrush"]
        : new SolidColorBrush(isFrozen ? Ice.Mark : ProgramPalette.For(accentColor).Deep);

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
        _lockFlyout?.Hide();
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
                ShowLockReason(Day);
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
        if (_cross is not null && !HoldsMarks && Day is { } day)
        {
            _cross.Seed = day.Seed;
            _cross.Inks = day.Inks;
        }

        ApplyStrokes(animate: false);
        ApplyText();
    }

    private void ApplyStrokes(bool animate)
    {
        if (_cross is null || HoldsMarks)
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

        if (_cross is not null && !HoldsMarks)
        {
            _cross.Seed = day.Seed;
            _cross.Inks = day.Inks;
        }

        AutomationProperties.SetName(this, day.AutomationName);
        AutomationProperties.SetAutomationId(this, $"CalendarDay{day.DayNumber}");
        _dayNumber.Text = day.DayNumber.ToString(CultureInfo.CurrentCulture);
        _date!.Text = day.DateLabel;
        _today!.Visibility = Visible(day.IsToday);
        _bonus!.Visibility = Visible(day.BonusCount > 0);
        _date.Margin = new Thickness(0, 4, day.BonusCount > 0 ? 24 : 0, 0);
        _missed!.Visibility = Visible(day.IsMissed);
        _resultText!.Text = day.ResultText;

        // A strike is more than missed: the day number gets a ring, never just the empty outline.
        _strikeRing!.BorderThickness = new Thickness(day.IsStruck ? 2 : 0);
        _strikeRing.CornerRadius = new CornerRadius(day.IsStruck ? 12 : 0);
        _strikeRing.Padding = new Thickness(day.IsStruck ? 6 : 0, 0, day.IsStruck ? 6 : 0, 0);

        _bonusText!.Text = day.BonusCount > 1 ? $"+{day.BonusCount}" : "+";

        // Locked and rest days read quieter; the X stays at full strength. High contrast keeps full-strength text.
        _content!.Opacity = day.IsFuture && !day.IsFrozen && !IsHighContrast ? 0.6 : 1;
        _title!.Opacity = day.IsRestDay && !day.IsFrozen && !IsHighContrast ? 0.7 : 1;
        ApplyColors(day);
        UpdateTicks();
        UpdateSize(ActualWidth, ActualHeight);
    }

    private static Visibility Visible(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    // High contrast never fills: the card, the system colours and the X say it.
    private void ApplyColors(CalendarDayViewModel day)
    {
        if (day.IsFrozen && !HoldsMarks && !IsHighContrast)
        {
            Freeze(day);
            return;
        }

        var ink = DayInk.For(MarkerInk.Current, day.AccentColor, ActualTheme == ElementTheme.Dark);
        if (day.IsComplete && !HoldsMarks && !IsHighContrast && HasMarks(day) && ink is { Fill: { } fill, Text: { } text })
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

    // Over everything else the day could be: crossed days freeze too, they only stay deeper blue
    private void Freeze(CalendarDayViewModel day)
    {
        var isDark = ActualTheme == ElementTheme.Dark;
        var isCrossed = day.IsComplete && HasMarks(day);
        SolidColorBrush text = new(Ice.Text(isDark, isCrossed)), border = new(Ice.Border(isDark, isCrossed));
        _fillHover!.Visibility = Visibility.Collapsed;
        Background = Ice.Sheet(isDark, isCrossed);
        BorderBrush = day.IsMissed ? new SolidColorBrush(Microsoft.UI.Colors.Transparent) : border;
        _result!.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _cross!.MarkerBrush = text;
        _today!.BorderBrush = text;
        _strikeRing!.BorderBrush = text;
        foreach (var block in TextBlocks)
        {
            block.Foreground = text;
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
        var hasMarks = HasMarks(day) && !HoldsMarks;
        var narrow = width < DateMinWidth;
        var isTall = height >= TallHeight;

        // Tall days leave room for the number above the X and, when wide too, for the workout below it
        var side = _isCompact ? Math.Min(width * 0.86, height * 0.86) : Math.Min(width * 0.74, height * (_isLarge ? 0.54 : 0.74));
        _cross!.Width = _cross.Height = side;
        _cross.Margin = new Thickness(0, _isCompact && isTall ? 24 : 0, 0, 0);

        // Low compact cells have room for the number or the X, not both
        _dayNumber.Visibility = Visible(!_isCompact || isTall || !hasMarks);
        _dayNumber.FontSize = _isLarge && !_isCompact && !hasMarks ? 48 : Math.Clamp(width * 0.26, 16, hasMarks ? 20 : 26);

        // In a low cell the X is level with the date and would run through it
        var isDateFree = !hasMarks || _isLarge || (width - side) / 2 >= DateWidth;
        var showDate = isDateFree && width >= (day.BonusCount > 0 ? DateWithStickerMinWidth : DateMinWidth);
        _date!.Visibility = Visible(showDate);

        // A done day is its X; only a large one has room to name the workout too. Compact cells just say "Rest", low ones nothing.
        var isDone = day.IsComplete && hasMarks;
        var showTitle = _isCompact ? isTall && day.IsRestDay && !isDone : _isLarge || !isDone;
        SetTitle(day, withResult: _isLarge && !_isCompact);
        _title!.Visibility = Visible(showTitle);
        _title.MaxLines = narrow ? 1 : 2;
        _title.TextWrapping = narrow ? TextWrapping.NoWrap : TextWrapping.Wrap;
        _result!.Visibility = Visible(day.ResultText.Length > 0 && !_isCompact && !_isLarge);

        string[] hidden = [.. showTitle && !day.IsMissed ? (string[])[] : [day.Title], .. showDate || day.DateLabel.Length == 0 ? (string[])[] : [day.DateLabel]];
        ToolTipService.SetToolTip(this, hidden.Length > 0 ? string.Join(", ", hidden) : null);

        // A phone has room for a dot, not for the sticker
        _bonus!.Height = _bonus.MinWidth = _isCompact ? 12 : 20;
        _bonus.CornerRadius = new CornerRadius(_isCompact ? 6 : 10);
        _bonus.Padding = new Thickness(_isCompact ? 0 : 4, 0, _isCompact ? 0 : 4, 0);
        _bonusText!.Visibility = Visible(!_isCompact);

        UpdateTicks();
    }

    private void SetTitle(CalendarDayViewModel day, bool withResult)
    {
        _title!.Inlines.Clear();
        _title.Inlines.Add(new Run { Text = day.Caption });
        if (withResult && day.ResultText.Length > 0)
        {
            _title.Inlines.Add(new Run { Text = $" {day.ResultText}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        }
    }

    private void UpdateTicks()
    {
        if (_ticks is null || _cross is null || Day is not { } day)
        {
            return;
        }

        // Full cells show ticks only for 3+ session days; compact cells have no title, so any multi-session day gets them.
        // A finished day is its X alone there.
        var show = _isCompact ? day.Sessions.Count > 1 && !day.IsComplete : day.ShowsTicks;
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

    private void ShowLockReason(CalendarDayViewModel day)
    {
        TextBlock reason = new() { Text = day.LockReason, TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetAutomationId(reason, "CalendarLockReason");
        AutomationProperties.SetLiveSetting(reason, AutomationLiveSetting.Polite);
        StackPanel content = new()
        {
            MaxWidth = 280,
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = $"{string.Format(CultureInfo.CurrentCulture, Localizer.Instance["CalendarDayNumberFormat"], day.DayNumber)} · {day.DateLabel}", Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"] },
                new TextBlock { Text = day.Title, TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] },
                reason,
            },
        };

        _lockFlyout?.Hide();
        _lockFlyout = new() { Content = content };
        _lockFlyout.Opened += (_, _) => FrameworkElementAutomationPeer.CreatePeerForElement(reason)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        _lockFlyout.ShowAt(this);
    }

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

    /// <summary>Where the cross goes, seen from another element.</summary>
    internal Rect? MarkBounds(UIElement relativeTo) =>
        _cross is { ActualWidth: > 0 } cross
            ? cross.TransformToVisual(relativeTo).TransformBounds(new Rect(0, 0, cross.ActualWidth, cross.ActualHeight))
            : default(Rect?);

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
