using System.ComponentModel;
using Microsoft.UI.Xaml.Input;
using ShowUp.Core.Tracking;
using ShowUp.Core.Marking;
using ShowUp.Core.ViewModels;
using VirtualKey = Windows.System.VirtualKey;

namespace ShowUp.Controls;

/// <summary>The program calendar with its header, today's photo and the empty state.</summary>
public sealed partial class ProgramCalendarControl : UserControl
{
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(ProgramCalendarViewModel), typeof(ProgramCalendarControl),
        new PropertyMetadata(null, (d, e) => ((ProgramCalendarControl)d).OnViewModelChanged(e.OldValue as ProgramCalendarViewModel, e.NewValue as ProgramCalendarViewModel)));

    public static readonly DependencyProperty TodayProperty = DependencyProperty.Register(
        nameof(Today), typeof(TodayViewModel), typeof(ProgramCalendarControl), new PropertyMetadata(null));

    private const double NarrowWidth = 640;

    private CalendarDayCell? _landingCell;
    private int? _landingDay;

    public ProgramCalendarControl() => InitializeComponent();

    /// <summary>Today's workouts: the photo, the other programs and the bonus workouts.</summary>
    public TodayViewModel? Today
    {
        get => (TodayViewModel?)GetValue(TodayProperty);
        set => SetValue(TodayProperty, value);
    }

    public ICrossSurfaceHost? SurfaceHost
    {
        get => Hero.SurfaceHost;
        set => Hero.SurfaceHost = value;
    }

    public ProgramCalendarViewModel? ViewModel
    {
        get => (ProgramCalendarViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public static string StripId(int week) => $"CalendarStripWeek{week}";

    /// <summary>No more columns than weeks, so a short program fills the strip.</summary>
    public static int StripColumns(int weeks) => Math.Max(1, weeks);

    public static string OpenWeekId(int week) => $"CalendarOpenWeek{week}";

    /// <summary>Still to do: neither done, missed nor today.</summary>
    public static Visibility OpenDayVisibility(bool isComplete, bool isMissed, bool isToday) =>
        isComplete || isMissed || isToday ? Visibility.Collapsed : Visibility.Visible;

    private void OnViewModelChanged(ProgramCalendarViewModel? oldValue, ProgramCalendarViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= ViewModel_PropertyChanged;
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += ViewModel_PropertyChanged;
            SelectView();
        }
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProgramCalendarViewModel.ViewMode))
        {
            SelectView();
        }
    }

    private void SelectView() => ViewSelector.SelectedItem = ViewModel?.IsCalendarView == true ? CalendarItem : WeekItem;

    private void ViewSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (ViewModel is { } viewModel && sender.SelectedItem is { } item)
        {
            viewModel.ViewMode = item == CalendarItem ? CalendarViewMode.Calendar : CalendarViewMode.Week;
        }
    }

    // A phone has no room for commands next to the name: all of them go behind the three dots, above Stop program
    private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var narrow = e.NewSize.Width < NarrowWidth;
        var (from, to) = narrow ? (Commands.PrimaryCommands, Commands.SecondaryCommands) : (Commands.SecondaryCommands, Commands.PrimaryCommands);
        var moving = from.Where(c => c != StopSeparator && c != StopCommand).ToList();
        for (int i = 0; i < moving.Count; i++)
        {
            from.Remove(moving[i]);
            to.Insert(narrow ? i : to.Count, moving[i]);
        }

        // Nothing to separate it from while the other commands are outside the menu
        StopSeparator.Visibility = narrow ? Visibility.Visible : Visibility.Collapsed;
    }

    // Today's day waits for its cross while that is still on the photo
    private void Hero_Landing(TodayHero sender, object? args)
    {
        _landingCell = AnimationsEnabled && TodayCell() is { } cell && IsOnScreen(cell) ? cell : null;
        if (_landingCell is not null)
        {
            _landingDay = _landingCell.Day?.DayIndex;
            _landingCell.HoldsMarks = true;
        }
    }

    private async void Hero_Landed(TodayHero sender, object? args)
    {
        if (_landingCell is not { } cell)
        {
            return;
        }

        _landingCell = null;

        // Another week can be on screen by now, and the cell show another day
        if (cell.Day?.DayIndex == _landingDay && cell.HasNewMarks && IsLoaded && IsOnScreen(cell))
        {
            await InkFlight.PlayAsync(sender.CrossOnPhoto, cell, cell.InkColor, FlightLayer);
        }

        cell.HoldsMarks = false;
    }

    private static bool AnimationsEnabled => App.Current.Services.GetService<IMotionPreference>()?.AnimationsEnabled ?? true;

    private CalendarDayCell? TodayCell()
    {
        var rows = Rows;
        for (var week = 0; week < rows.Count; week++)
        {
            var day = rows[week].Days.ToList().FindIndex(d => d.IsToday);
            if (day >= 0)
            {
                var cells = ViewModel?.IsWeekView == true ? ShownWeekCells : WeeksRepeater.TryGetElement(week) is { } row ? CellsOf(row) : null;
                return cells is not null && day < cells.Children.Count ? cells.Children[day] as CalendarDayCell : null;
            }
        }

        return null;
    }

    private bool IsOnScreen(CalendarDayCell cell)
    {
        var top = cell.TransformToVisual(Scroller).TransformPoint(default).Y;
        return top >= 0 && top + cell.ActualHeight <= Scroller.ViewportHeight;
    }

    private static CalendarWeekCells? CellsOf(UIElement element) =>
        (element as Panel)?.Children.OfType<CalendarWeekCells>().FirstOrDefault();

    // The rows of days on screen: one in the Week view
    private IReadOnlyList<CalendarWeekViewModel> Rows =>
        ViewModel is not { } viewModel ? [] : viewModel.IsWeekView ? viewModel.ShownWeek is { } week ? [week] : [] : viewModel.Weeks;

    // A week scrolled far away isn't realized yet: ask for it.
    private CalendarWeekCells? RowAt(int index) =>
        ViewModel?.IsWeekView == true ? ShownWeekCells : CellsOf(WeeksRepeater.TryGetElement(index) ?? WeeksRepeater.GetOrCreateElement(index));

    private void WeeksRepeater_ElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        if (CellsOf(args.Element) is { } cells)
        {
            cells.ActionRequested -= Cells_ActionRequested;
            cells.ActionRequested += Cells_ActionRequested;
        }
    }

    private void WeeksRepeater_ElementClearing(ItemsRepeater sender, ItemsRepeaterElementClearingEventArgs args)
    {
        if (CellsOf(args.Element) is { } cells)
        {
            cells.ActionRequested -= Cells_ActionRequested;
        }
    }

    private void Cells_ActionRequested(CalendarDayCell cell, CalendarCellAction action)
    {
        if (ViewModel is not { } viewModel || cell.Day is not { } day)
        {
            return;
        }

        switch (action)
        {
            case CalendarCellAction.Cross when day.IsToday && CrossOnPhoto(viewModel, day):
                break;
            case CalendarCellAction.Cross:
                viewModel.CrossNextCommand.Execute(day);
                break;
            case CalendarCellAction.Uncross:
                viewModel.UncrossLastCommand.Execute(day);
                break;
            case CalendarCellAction.LogBonus:
                viewModel.LogBonusCommand.Execute(day);
                break;
            case CalendarCellAction.Details:
                viewModel.OpenDayCommand.Execute(day);
                break;
        }
    }

    // Today is crossed on its photo, so it's the workout named there, and never twice at once
    private bool CrossOnPhoto(ProgramCalendarViewModel viewModel, CalendarDayViewModel day)
    {
        if (Today?.Hero is not { } hero || hero.EnrollmentId != viewModel.EnrollmentId || hero.Program.DayNumber != day.DayNumber)
        {
            return false;
        }

        if (hero.CrossCommand.IsRunning)
        {
            Hero.StartBringIntoView();
            return true;
        }

        if (!hero.CrossCommand.CanExecute(null))
        {
            return false;
        }

        hero.CrossCommand.Execute(null);
        return true;
    }

    // Arrow keys, Home and End walk the days; the whole grid is one tab stop.
    private void Days_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        CalendarFocusMove? move = e.Key switch
        {
            VirtualKey.Left => CalendarFocusMove.Left,
            VirtualKey.Right => CalendarFocusMove.Right,
            VirtualKey.Up => CalendarFocusMove.Up,
            VirtualKey.Down => CalendarFocusMove.Down,
            VirtualKey.Home => CalendarFocusMove.Home,
            VirtualKey.End => CalendarFocusMove.End,
            _ => null,
        };
        if (move is null || CellOf(e.OriginalSource) is not { } cell || Locate(cell) is not { } from)
        {
            return;
        }

        int[] lengths = [.. Rows.Select(w => w.Days.Count)];
        if (CalendarFocusMap.Move(from.Week, from.Day, move.Value, lengths) is { } target)
        {
            e.Handled = true;
            FocusCell(target.Week, target.Day);
        }
    }

    // Tab lands on today, not on day 1 of a 90-day program.
    private void Days_GettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        // Only Tab arriving from outside the grid: arrow moves, and focus restored after a dialog or the cross
        // moment closes, are left where they are.
        if (args.InputDevice != FocusInputDeviceKind.Keyboard
            || args.Direction is not (FocusNavigationDirection.Next or FocusNavigationDirection.Previous)
            || CellOf(args.OldFocusedElement) is not null)
        {
            return;
        }

        var rows = Rows;
        for (int week = 0; week < rows.Count; week++)
        {
            int day = rows[week].Days.ToList().FindIndex(d => d.IsToday);
            if (day >= 0)
            {
                if (RowAt(week) is { } cells && day < cells.Children.Count && !ReferenceEquals(cells.Children[day], args.NewFocusedElement))
                {
                    args.TrySetNewFocusedElement(cells.Children[day]);
                }

                return;
            }
        }
    }

    private static CalendarDayCell? CellOf(object? source)
    {
        for (var node = source as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is CalendarDayCell cell)
            {
                return cell;
            }
        }

        return null;
    }

    private (int Week, int Day)? Locate(CalendarDayCell cell)
    {
        if (VisualTreeHelper.GetParent(cell) is not CalendarWeekCells cells)
        {
            return null;
        }

        int day = cells.Children.IndexOf(cell);
        int week = cells == ShownWeekCells ? 0 : VisualTreeHelper.GetParent(cells) is UIElement row ? WeeksRepeater.GetElementIndex(row) : -1;
        return week < 0 || day < 0 ? null : (week, day);
    }

    private void FocusCell(int week, int day)
    {
        if (RowAt(week) is { } cells && day < cells.Children.Count && cells.Children[day] is CalendarDayCell cell)
        {
            cell.Focus(FocusState.Keyboard);
            cell.StartBringIntoView();
        }
    }

    /// <summary>A lock for strict, an open lock for lenient.</summary>
    public static string ModeGlyph(bool isStrict) => isStrict ? "\uE72E" : "\uE785";

    private void ProgramSwitcher_DropDownOpened(object sender, object e) =>
        ShowUp.Controls.ProgramSwitcherAutomation.TagContainers((ComboBox)sender);
}
