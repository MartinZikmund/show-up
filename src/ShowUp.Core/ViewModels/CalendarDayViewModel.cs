using System.Globalization;
using ShowUp.Core.Localization;
using ShowUp.Core.Marking;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.ViewModels;

public sealed record SessionItem(int Index, string Name, bool IsDone);

/// <summary>One cell of the program calendar. Updated in place on refresh, so a cell only animates what changed.</summary>
public sealed partial class CalendarDayViewModel : ObservableObject
{
    private readonly IStringLocalizer _localizer;

    public CalendarDayViewModel(int dayIndex, IStringLocalizer localizer)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dayIndex);
        DayIndex = dayIndex;
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
    }

    public int DayIndex { get; }

    public int DayNumber => DayIndex + 1;

    [ObservableProperty]
    public partial DateOnly Date { get; private set; }

    [ObservableProperty]
    public partial string DateLabel { get; private set; } = "";

    /// <summary>"Wed", or "Today".</summary>
    [ObservableProperty]
    public partial string WeekdayLabel { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCross))]
    public partial IReadOnlyList<SessionItem> Sessions { get; private set; } = [];

    /// <summary>A session is left to cross, optional ones included; otherwise a tap offers to uncross.</summary>
    public bool CanCross => Sessions.Any(s => !s.IsDone);

    /// <summary>Session names joined for display ("Pure Cardio + Cardio Abs").</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption))]
    public partial string Title { get; private set; } = "";

    /// <summary>What the cell says at the bottom: the workout, or that it was missed.</summary>
    public string Caption => IsMissed ? _localizer["CalendarMissed"].Value : Title;

    /// <summary>The day's one logged number ("10:40"), or empty.</summary>
    [ObservableProperty]
    public partial string ResultText { get; private set; } = "";

    /// <summary>The program's colour, which fills a crossed day.</summary>
    [ObservableProperty]
    public partial string AccentColor { get; private set; } = "";

    /// <summary>Generated marker strokes (<see cref="MarkerAppearance.StrokesFor"/>); drawn sessions are in <see cref="Inks"/>.</summary>
    [ObservableProperty]
    public partial int MarkStrokes { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<string> Inks { get; private set; } = [];

    [ObservableProperty]
    public partial bool ShowsTicks { get; private set; }

    [ObservableProperty]
    public partial bool IsToday { get; private set; }

    [ObservableProperty]
    public partial bool IsFuture { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption))]
    public partial bool IsMissed { get; private set; }

    /// <summary>The program is on a break right now (docs/breaks.md): the whole calendar is, crossed days too.</summary>
    [ObservableProperty]
    public partial bool IsPaused { get; private set; }

    /// <summary>Which strike this missed day is (1-3, docs/three-strikes.md); 0 when it isn't one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStruck))]
    public partial int StrikeNumber { get; private set; }

    public bool IsStruck => StrikeNumber > 0;

    /// <summary>Can't be crossed now: a future day, or in strict mode a day older than yesterday (yesterday after noon).</summary>
    [ObservableProperty]
    public partial bool IsLocked { get; private set; }

    /// <summary>A rest day, or one whose sessions are all optional (<see cref="DayStatus.CountsAsRest"/>).</summary>
    [ObservableProperty]
    public partial bool IsRestDay { get; private set; }

    /// <summary>Every required session is crossed.</summary>
    [ObservableProperty]
    public partial bool IsComplete { get; private set; }

    [ObservableProperty]
    public partial int BonusCount { get; private set; }

    [ObservableProperty]
    public partial int Seed { get; private set; }

    /// <summary>A session was crossed after the day's date (backfilled).</summary>
    [ObservableProperty]
    public partial bool IsLate { get; private set; }

    [ObservableProperty]
    public partial string AutomationName { get; private set; } = "";

    /// <summary>Why the last tap was refused; the cell shows it when it shakes.</summary>
    public string LockReason { get; private set; } = "";

    /// <summary>The program ended: the day is only looked at, and none is today or still to come.</summary>
    public bool IsEnded { get; private set; }

    /// <summary>Set when a locked day is tapped; the cell shakes and clears it.</summary>
    [ObservableProperty]
    public partial bool ShakeRequested { get; set; }

    /// <summary>False while a cross moment shows the cross big, so the cell lands it without animating.</summary>
    public bool AnimateMarks { get; set; } = true;

    internal void Refuse(string reason)
    {
        LockReason = reason;
        ShakeRequested = false;
        ShakeRequested = true;
    }

    internal void Update(
        DayStatus status,
        IReadOnlyList<CompletedSession> completions,
        IReadOnlyList<string> sessionNames,
        int bonusCount,
        DateOnly today,
        bool canCross = true,
        int strikeNumber = 0,
        string accentColor = "",
        string resultText = "",
        bool ended = false,
        ScheduleBreak? pausedBy = null)
    {
        IsEnded = ended;
        var autos = completions.Where(c => c.InkJson is null).Select(c => c.SessionIndex).ToHashSet();
        IReadOnlyList<SessionItem> sessions =
            [.. sessionNames.Select((name, i) => new SessionItem(i, name, status.CompletedSessions.Contains(i)))];
        IReadOnlyList<string> inks = [.. completions.Where(c => c.InkJson is not null).Select(c => c.InkJson!)];

        Date = status.Date;
        IsPaused = pausedBy is not null;

        // An open break has no end, so the days after it have no date
        var hasDate = pausedBy is not { Until: null } || status.Date <= today;
        DateLabel = hasDate ? FormatDate(status.Date, _localizer) : "";
        if (!Sessions.SequenceEqual(sessions))
        {
            Sessions = sessions;
        }

        Title = string.Join(" + ", sessionNames);
        IsToday = !ended && status.Date == today;
        WeekdayLabel = !hasDate ? "" : IsToday ? _localizer["CalendarTodayLabel"].Value : CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedDayName(status.Date.DayOfWeek);
        IsFuture = status.Date > today;
        IsMissed = status.IsMissed(today);
        StrikeNumber = strikeNumber;
        IsLocked = IsFuture || !canCross;
        IsRestDay = status.CountsAsRest;
        IsComplete = status.Progress == DayProgress.Complete || status.CompletedSessions.Count >= status.SessionCount;
        BonusCount = bonusCount;
        AccentColor = accentColor;
        ResultText = resultText;
        IsLate = completions.Any(c => c.CompletedOn > status.Date);
        ShowsTicks = status.ShowsSessionTicks || (status.RequiredCount == 0 && !status.IsRestDay);

        // Seed and ink before strokes: a seed change redraws, which would cut a stroke animation short.
        Seed = SeedFor(completions, DayIndex);
        if (!Inks.SequenceEqual(inks))
        {
            Inks = inks;
        }

        MarkStrokes = MarkerAppearance.StrokesFor(status, autos);
        AutomationName = BuildAutomationName(status, sessionNames);
    }

    internal static string FormatDate(DateOnly date, IStringLocalizer localizer)
    {
        var format = localizer["CalendarDateFormat"];
        return date.ToString(format.ResourceNotFound ? "d" : format.Value, CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// The day's earliest completion picks the wobble, so uncrossing and re-crossing a session never reshapes the others.
    /// </summary>
    internal static int SeedFor(IReadOnlyList<CompletedSession> dayCompletions, int dayIndex) =>
        dayCompletions
            .OrderBy(c => c.CompletedAt)
            .ThenBy(c => c.CompletionId.ToString("D"), StringComparer.Ordinal)
            .Select(c => (int?)MarkerGeometry.SeedFrom(c.CompletionId))
            .FirstOrDefault() ?? dayIndex;

    private string BuildAutomationName(DayStatus status, IReadOnlyList<string> sessionNames)
    {
        List<string> parts = [_localizer["CalendarDayNumberFormat", DayNumber].Value];
        if (sessionNames.Count > 0)
        {
            parts.Add(string.Join(_localizer["CalendarSessionJoin"].Value, sessionNames));
        }

        var done = status.CompletedSessions.Count(i => !status.OptionalSessions.Contains(i));
        if (IsComplete)
        {
            parts.Add(_localizer["CalendarDayDone"].Value);
        }
        else if (done > 0)
        {
            parts.Add(_localizer["CrossMomentProgressFormat", done, status.RequiredCount].Value);
        }
        else if (!IsRestDay && !IsFuture)
        {
            parts.Add(_localizer[IsMissed ? "CalendarDayMissed" : "CalendarDayNotDone"].Value);
        }

        if (ResultText.Length > 0)
        {
            parts.Add(ResultText);
        }

        if (IsStruck)
        {
            parts.Add(_localizer["CalendarDayStrikeFormat", StrikeNumber].Value);
        }

        if (IsToday)
        {
            parts.Add(_localizer["CalendarDayToday"].Value);
        }
        else if (IsFuture && !IsEnded)
        {
            parts.Add(_localizer[IsPaused ? "CalendarDayPaused" : "CalendarDayUpcoming"].Value);
        }
        else if (IsLocked && !IsComplete && !IsEnded)
        {
            parts.Add(_localizer["CalendarDayLocked"].Value);
        }

        if (BonusCount > 0)
        {
            parts.Add(_localizer.Format("CalendarDayBonus", BonusCount));
        }

        if (DateLabel.Length > 0)
        {
            parts.Add(DateLabel);
        }

        return string.Join(", ", parts);
    }
}
