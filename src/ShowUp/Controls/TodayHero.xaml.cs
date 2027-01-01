using System.ComponentModel;
using System.Globalization;
using System.Windows.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using ShowUp.Core.Marking;
using ShowUp.Core.ViewModels;
using ShowUp.Services.Localization;
using ShowUp.Services.Marking;
using Windows.UI.ViewManagement;
using VirtualKey = Windows.System.VirtualKey;

namespace ShowUp.Controls;

/// <summary>
/// Today's workout over its photo. Cross it off, and the photo is the paper: the cross is drawn on it, settles
/// beside the name, and the picture floods with the program's colour.
/// </summary>
public sealed partial class TodayHero : UserControl, ICrossSurface
{
    private const double NarrowWidth = 600;
    private const double LargeTitleWidth = 880;
    private const int LongTitle = 22;
    private const double PhotoMinHeight = 400;
    private const double DimmedOpacity = 0.45;
    private static readonly TimeSpan _settleTime = TimeSpan.FromMilliseconds(380);
    private static readonly TimeSpan _rollTime = TimeSpan.FromMilliseconds(400);

    // The cross is saved within a frame or two; if that never comes, the photo goes back to what is true
    private static readonly TimeSpan _saveTimeout = TimeSpan.FromSeconds(3);

    public static readonly DependencyProperty HeroProperty = DependencyProperty.Register(
        nameof(Hero), typeof(TodayHeroViewModel), typeof(TodayHero),
        new PropertyMetadata(null, (d, e) => ((TodayHero)d).OnHeroChanged((TodayHeroViewModel?)e.OldValue, (TodayHeroViewModel?)e.NewValue)));

    public static readonly DependencyProperty OpenProCommandProperty = DependencyProperty.Register(
        nameof(OpenProCommand), typeof(ICommand), typeof(TodayHero), new PropertyMetadata(null));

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

    private readonly DispatcherQueueTimer _saveTimer;
    private readonly List<Storyboard> _running = [];
    private IDisposable? _registration;
    private TaskCompletionSource<CrossMomentResult>? _drawn;
    private CrossMomentDrawRequest? _request;
    private InkSession? _session;
    private bool _isNarrow;
    private bool _isLanding;
    private bool _isSettling;
    private bool _isStroking;
    private bool _landsInCalendar;
    private bool _animateMarks;
    private bool _rollStreak;
    private bool _isCelebrating;
    private bool _focusWhenEnabled;
    private FocusState _focusState = FocusState.Programmatic;
    private int _shownStreak;

    public TodayHero()
    {
        InitializeComponent();
        Pen.OpenProCommand = new RelayCommand(OpenProFromPen);
        _saveTimer = DispatcherQueue.CreateTimer();
        _saveTimer.IsRepeating = false;
        _saveTimer.Interval = _saveTimeout;
        _saveTimer.Tick += (_, _) => EndLanding();
        Cross.StrokesDrawn += (_, _) => OnStrokesDrawn();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        ActualThemeChanged += (_, _) => ApplyInk();
    }

    /// <summary>A cross was accepted; it is still on its way to its place on the photo.</summary>
    public event TypedEventHandler<TodayHero, object?>? Landing;

    /// <summary>The cross is saved and in place. Follows every <see cref="Landing"/>.</summary>
    public event TypedEventHandler<TodayHero, object?>? Landed;

    public TodayHeroViewModel? Hero
    {
        get => (TodayHeroViewModel?)GetValue(HeroProperty);
        set => SetValue(HeroProperty, value);
    }

    public ICommand? OpenProCommand
    {
        get => (ICommand?)GetValue(OpenProCommandProperty);
        set => SetValue(OpenProCommandProperty, value);
    }

    /// <summary>The window's <see cref="ICrossSurfaceHost"/>; while the photo is on the page, today's cross is drawn on it.</summary>
    public ICrossSurfaceHost? SurfaceHost
    {
        get;
        set
        {
            field = value;
            Register();
        }
    }

    /// <summary>The day's cross in its place on the photo.</summary>
    public MarkerCrossControl CrossOnPhoto => Cross;

    private bool IsDrawing => _drawn is not null;

    private static bool AnimationsEnabled => App.Current.Services.GetService<IMotionPreference>()?.AnimationsEnabled ?? true;

    private static bool IsHighContrast => _accessibility.Value?.HighContrast ?? false;

    private static IMarkingFeedback? Feedback => App.Current.Services.GetService<IMarkingFeedback>();

    public static Visibility VisibleWhen(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility VisibleWithText(string? text) => VisibleWhen(!string.IsNullOrEmpty(text));

    public static Visibility VisibleToCross(HeroState state) => VisibleWhen(state is HeroState.Ready or HeroState.PartlyDone);

    public static string FactLine(string? progress, string? duration, string? lastTime, string? result, string? toGo) =>
        string.Join("  ·  ", new[] { progress, duration, lastTime, result, toGo }.Where(t => !string.IsNullOrEmpty(t)));

    public bool CanShow(CrossMomentInfo info) =>
        IsLoaded && !IsDrawing && Hero?.Offers(info) == true;

    public Task<CrossMomentResult> DrawAsync(CrossMomentDrawRequest request)
    {
        EndLanding();
        var drawn = _drawn = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _request = request;
        _session = new(App.Current.Services.GetService<TimeProvider>() ?? TimeProvider.System);

        // Finished can fire on the timer's thread, where DispatcherQueue isn't reachable: capture it here
        var dispatcher = DispatcherQueue;
        _session.Finished += (_, _) => dispatcher.TryEnqueue(FinishDrawn);

        ActionsHost.MinHeight = ActionsHost.ActualHeight;
        ActionsHost.MinWidth = _isNarrow ? 0 : ActionsHost.ActualWidth;
        ResetPad();

        // The cross before this one may still be on its way
        _isStroking = false;
        OnMaybeLanded();
        Pad.Session = _session;
        Pad.IsHitTestVisible = true;
        Pad.Visibility = Visibility.Visible;

        var openedByKeyboard = (XamlRoot is { } root ? FocusManager.GetFocusedElement(root) : null) is Control { FocusState: FocusState.Keyboard };
        _focusState = openedByKeyboard ? FocusState.Keyboard : FocusState.Programmatic;
        _focusWhenEnabled = false;
        Hero!.IsDrawing = true;
        Refresh();
        StartBringIntoView();
        DoItForMeButton.Focus(_focusState);
        Announce(DrawActions, Localizer.Instance["DrawAnnouncement"]);
        return drawn.Task;
    }

    /// <summary>The marker did the drawing and the day is saved: play the strokes that are new.</summary>
    public Task ShowAsync(CrossMomentInfo info)
    {
        StartBringIntoView();
        if (info.StrokesAfter > info.StrokesBefore && AnimationsEnabled)
        {
            Cross.AnimateChanges = false;
            Cross.Strokes = info.StrokesBefore;
            Cross.AnimateChanges = true;
            Cross.Strokes = info.StrokesAfter;
        }

        AnnounceCaption(info);
        return Task.CompletedTask;
    }

    public void TakeFocus() => FocusActions();

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        MarkerInk.Changed += OnMarkerInkChanged;
        Register();
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        MarkerInk.Changed -= OnMarkerInkChanged;
        Cancel();
        ResetPad();
        EndLanding();
        _registration?.Dispose();
        _registration = null;
    }

    private void Register()
    {
        if (IsLoaded)
        {
            _registration ??= SurfaceHost?.Register(this);
        }
    }

    private void OnMarkerInkChanged(object? sender, EventArgs e) => ApplyInk();

    private void OnHeroChanged(TodayHeroViewModel? oldHero, TodayHeroViewModel? newHero)
    {
        Cancel();
        EndLanding();
        if (oldHero is not null)
        {
            oldHero.Updated -= Hero_Updated;
            oldHero.Program.PropertyChanged -= Program_PropertyChanged;
        }

        if (newHero is not null)
        {
            newHero.Updated += Hero_Updated;
            newHero.Program.PropertyChanged += Program_PropertyChanged;
            _shownStreak = newHero.Streak;
        }

        Refresh();
    }

    private void Program_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TodayProgramViewModel.MarkStrokes) or nameof(TodayProgramViewModel.Seed) or nameof(TodayProgramViewModel.Inks))
        {
            ApplyMarks();
        }
    }

    private void Hero_Updated(object? sender, EventArgs e)
    {
        if (_isLanding)
        {
            EndLanding();
        }
        else if (_request is { } request && Hero?.Offers(request.Info) == false)
        {
            Cancel();
        }
        else
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        if (Hero is not { } hero)
        {
            return;
        }

        var isDone = hero.State == HeroState.Done;
        var isBusy = IsDrawing || _isLanding;
        Frozen.Visibility = VisibleWhen(hero.IsOnBreak);
        Photo.Visibility = Cross.Visibility = TextLayer.Visibility = VisibleWhen(!hero.IsOnBreak);

        // Only once it's shown: WinUI never loads a picture that was set while hidden
        Photo.PhotoKey = hero.IsOnBreak ? "" : hero.PhotoKey;
        Root.MinHeight = hero.IsOnBreak ? 0 : PhotoMinHeight;
        if (hero.IsOnBreak)
        {
            Frozen.ShowPhoto(hero.PhotoKey);
        }

        DayLine.Text = IsDrawing ? Localizer.Instance["TodayDrawPrompt"] : hero.DayText;
        Facts.Opacity = IsDrawing && !IsHighContrast ? DimmedOpacity : 1;
        Outline.Visibility = VisibleWhen(IsDrawing);
        DrawActions.Visibility = VisibleWhen(IsDrawing);
        Actions.Visibility = VisibleWhen(!isBusy);
        StreakPanel.Visibility = VisibleWhen(hero.Streak > 0);
        Photo.IsFlooded = isDone && MarkerInk.Current == MarkerColor.Auto;
        TitleText.Style = TitleStyle(hero, isDone);
        ShowStreak(hero.Streak);
        PlaceCross();
        ApplyInk();
        ApplyMarks();
    }

    private Style TitleStyle(TodayHeroViewModel hero, bool isDone)
    {
        var isLong = hero.Title.Length > LongTitle;
        var key = (isDone, _isNarrow) switch
        {
            (true, true) => "HeroTitleDoneNarrowTextBlockStyle",
            (true, false) => "HeroTitleDoneTextBlockStyle",
            (false, true) => isLong ? "HeroTitleDoneNarrowTextBlockStyle" : "HeroTitleNarrowTextBlockStyle",
            _ => Root.ActualWidth < LargeTitleWidth || isLong ? "HeroTitleNarrowTextBlockStyle" : "HeroTitleTextBlockStyle",
        };
        return (Style)Application.Current.Resources[key];
    }

    // The marks of the day are always there; while the user draws they step back like the name does
    private void ApplyMarks()
    {
        if (Hero is not { } hero || _isLanding)
        {
            return;
        }

        var program = hero.Program;

        // Seed first: a seed change redraws, which would cut the stroke animation short
        Cross.Seed = program.Seed;
        Cross.Inks = program.Inks;
        Cross.AnimateChanges = program.AnimateMarks || _animateMarks;
        Cross.Strokes = program.MarkStrokes;
        Cross.AnimateChanges = true;
        Cross.Opacity = _isSettling ? 0 : IsDrawing && !IsHighContrast ? DimmedOpacity : 1;
    }

    // White on the photo, or the colour the user picked in its version for dark backgrounds
    private void ApplyInk()
    {
        if (MarkerInk.Current == MarkerColor.Auto || IsHighContrast)
        {
            Cross.ClearValue(MarkerCrossControl.MarkerBrushProperty);
            Pad.ClearValue(InkPad.MarkerBrushProperty);
        }
        else
        {
            SolidColorBrush ink = new(DayInk.For(MarkerInk.Current, Hero?.AccentColor, isDark: true).Ink);
            Cross.MarkerBrush = ink;
            Pad.MarkerBrush = ink;
        }

        Photo.IsFlooded = Hero?.State == HeroState.Done && MarkerInk.Current == MarkerColor.Auto;
    }

    private void Root_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var isNarrow = e.NewSize.Width < NarrowWidth;
        if (isNarrow != _isNarrow)
        {
            // Ink is measured against the photo it was drawn on
            Cancel();
            _isNarrow = isNarrow;
            VisualStateManager.GoToState(this, isNarrow ? "Narrow" : "Wide", false);
        }

        Refresh();
    }

    // Hides the numbers above and below while they roll
    private void StreakRoll_SizeChanged(object sender, SizeChangedEventArgs e) =>
        StreakRoll.Clip = new RectangleGeometry { Rect = new(0, 0, e.NewSize.Width, e.NewSize.Height) };

    // The part of the photo no text needs: right of the name, or between the day and the name on a phone
    private void PlaceCross()
    {
        var (width, height) = (Root.ActualWidth, Root.ActualHeight);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var size = _isNarrow ? Math.Min(192, width * 0.5) : Math.Min(328, Math.Min(width * 0.36, height - 64));
        var left = _isNarrow ? (width - size) / 2 : (width * 0.59) - (size / 2);
        var top = _isNarrow ? 80 : (height - size) / 2;
        Cross.Width = size;
        Cross.Height = size;
        Cross.Margin = new(left, top, 0, 0);

        var isDone = Hero?.State == HeroState.Done;
        TitleText.MaxWidth = isDone && !_isNarrow ? Math.Max(200, left - 24) : 6 * TitleText.FontSize;
    }

    private void Hero_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (IsDrawing && e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            CancelAndFocus();
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => CancelAndFocus();

    private void CancelAndFocus()
    {
        Cancel();
        FocusActions();
    }

    private void PenFlyout_Opening(object sender, object e) => Pen.Refresh();

    private void OpenProFromPen()
    {
        PenFlyout.Hide();
        Cancel();
        OpenProCommand?.Execute(null);
    }

    private void Cancel()
    {
        if (_drawn is not { } drawn)
        {
            return;
        }

        StopDrawing();
        ResetPad();
        Refresh();
        drawn.TrySetResult(CrossMomentResult.Cancelled);
    }

    // The settled ink: save it as the day will show it, and move it there
    private void FinishDrawn()
    {
        if (_drawn is not { } drawn || _request is not { } request || _session is not { IsFinished: true } session)
        {
            return;
        }

        var strokes = session.Strokes;
        var ink = InkCodec.Encode(InkFit.ToSquare(strokes));
        StopDrawing();
        StartLanding(request.Info);
        Cross.Inks = [.. Hero?.Program.Inks ?? [], ink];
        Feedback?.DayTaken();
        Settle(strokes);
        if (!request.Info.IsCelebration)
        {
            AnnounceCaption(request.Info);
        }

        drawn.TrySetResult(CrossMomentResult.Drawn(ink));
    }

    private void DoItForMeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_drawn is not { } drawn || _request is not { } request)
        {
            return;
        }

        StopDrawing();
        ResetPad();
        StartLanding(request.Info);
        Cross.Opacity = 1;

        // A celebration draws the same strokes itself, big; twice would be once too many
        _animateMarks = !request.Info.IsCelebration;
        if (!request.Info.IsCelebration)
        {
            AnnounceCaption(request.Info);
        }

        drawn.TrySetResult(CrossMomentResult.Auto);
    }

    private void StopDrawing()
    {
        _session?.Dispose();
        _session = null;
        _drawn = null;
        _request = null;
        Pad.IsHitTestVisible = false;
        PenFlyout.Hide();
        if (Hero is { } hero)
        {
            hero.IsDrawing = false;
        }
    }

    private void StartLanding(CrossMomentInfo info)
    {
        _isLanding = true;
        _isCelebrating = info.IsCelebration;
        _rollStreak = !info.IsCelebration;
        _saveTimer.Start();
        if (!info.IsCelebration)
        {
            _landsInCalendar = true;
            Landing?.Invoke(this, null);
        }

        Refresh();
    }

    private void EndLanding()
    {
        _saveTimer.Stop();
        if (!_isLanding)
        {
            return;
        }

        _isLanding = false;
        ActionsHost.MinHeight = 40;
        ActionsHost.MinWidth = 0;
        var strokes = Cross.Strokes;
        _isStroking = _animateMarks && AnimationsEnabled && IsLoaded;
        Refresh();
        _isStroking &= Cross.Strokes > strokes;
        _animateMarks = false;
        _rollStreak = false;
        if (!_isCelebrating)
        {
            FocusActions();
        }

        OnMaybeLanded();
    }

    private void OnMaybeLanded()
    {
        if (_landsInCalendar && !_isLanding && !_isSettling && !_isStroking)
        {
            _landsInCalendar = false;
            Landed?.Invoke(this, null);
        }
    }

    // The button is disabled until the cancelled crossing has unwound
    private void CrossButton_IsEnabledChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_focusWhenEnabled && sender is Button { IsEnabled: true, Visibility: Visibility.Visible } button)
        {
            _focusWhenEnabled = false;
            button.Focus(_focusState);
        }
    }

    // Whatever was focused is gone; a keyboard user goes on from the buttons that took its place
    private void FocusActions()
    {
        if (XamlRoot is null)
        {
            return;
        }

        Actions.UpdateLayout();
        Button[] buttons = [CrossButton, UndoButton, OptionalButton];
        if (Array.Find(buttons, b => b.Visibility == Visibility.Visible) is not { } next)
        {
            return;
        }

        next.Focus(_focusState);
        _focusWhenEnabled = !next.IsEnabled;
    }

    private void OnStrokesDrawn()
    {
        if (Hero?.State == HeroState.Done && Cross.Strokes >= 2 && IsLoaded)
        {
            Feedback?.CrossLanded();
        }

        _isStroking = false;
        OnMaybeLanded();
    }

    // Moves the drawn strokes to where the cross control shows the same ink, then swaps the two
    private void Settle(IReadOnlyList<InkStroke> strokes)
    {
        var points = strokes.SelectMany(s => s.Points).ToList();
        if (!AnimationsEnabled || points.Count == 0)
        {
            ResetPad();
            Cross.Opacity = 1;
            return;
        }

        var side = Math.Min(Pad.ActualWidth, Pad.ActualHeight);
        double minX = points.Min(p => p.X) * side, maxX = points.Max(p => p.X) * side;
        double minY = points.Min(p => p.Y) * side, maxY = points.Max(p => p.Y) * side;
        var scale = InkFit.LongerSide * Cross.Width / Math.Max(1, Math.Max(maxX - minX, maxY - minY));
        var x = Cross.Margin.Left + (Cross.Width / 2) - (scale * (minX + maxX) / 2);
        var y = Cross.Margin.Top + (Cross.Height / 2) - (scale * (minY + maxY) / 2);

        Cross.Opacity = 0;
        _isSettling = true;
        Storyboard move = new();
        Add(move, PadMove, nameof(CompositeTransform.TranslateX), 0, x, _settleTime);
        Add(move, PadMove, nameof(CompositeTransform.TranslateY), 0, y, _settleTime);
        Add(move, PadMove, nameof(CompositeTransform.ScaleX), 1, scale, _settleTime);
        Add(move, PadMove, nameof(CompositeTransform.ScaleY), 1, scale, _settleTime);
        move.Completed += (_, _) =>
        {
            ResetPad();
            Cross.Opacity = 1;
            OnMaybeLanded();
        };
        _running.Add(move);
        move.Begin();
    }

    private void ResetPad()
    {
        foreach (var storyboard in _running)
        {
            storyboard.Stop();
        }

        _running.Clear();
        _isSettling = false;
        Pad.Session = null;
        Pad.Visibility = Visibility.Collapsed;
    }

    private void ShowStreak(int streak)
    {
        var before = _shownStreak;
        _shownStreak = streak;
        StreakNow.Text = streak.ToString(CultureInfo.CurrentCulture);
        if (!_rollStreak || before <= 0 || streak <= before || !AnimationsEnabled)
        {
            return;
        }

        StreakBefore.Text = before.ToString(CultureInfo.CurrentCulture);
        StreakBefore.Opacity = 1;
        var height = StreakNow.LineHeight;
        Storyboard roll = new() { FillBehavior = FillBehavior.Stop };
        Add(roll, StreakBeforeMove, nameof(TranslateTransform.Y), 0, -height, _rollTime);
        Add(roll, StreakNowMove, nameof(TranslateTransform.Y), height, 0, _rollTime);
        roll.Completed += (_, _) => StreakBefore.Opacity = 0;
        roll.Begin();
    }

    private static void Add(Storyboard storyboard, DependencyObject target, string property, double from, double to, TimeSpan duration)
    {
        DoubleAnimation animation = new()
        {
            From = from,
            To = to,
            Duration = duration,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        storyboard.Children.Add(animation);
    }

    private void AnnounceCaption(CrossMomentInfo info)
    {
        AutomationProperties.SetAccessibilityView(Announcer, AccessibilityView.Content);
        Announce(Announcer, CrossMomentCaption.Create(info, App.Current.Services.GetRequiredService<IStringLocalizer>()).Announcement);
    }

    // LiveSetting alone announces nothing: the live region has to raise LiveRegionChanged itself
    private static void Announce(FrameworkElement liveRegion, string text)
    {
        AutomationProperties.SetName(liveRegion, text);
        var peer = FrameworkElementAutomationPeer.FromElement(liveRegion) ?? FrameworkElementAutomationPeer.CreatePeerForElement(liveRegion);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
