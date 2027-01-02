using System.Globalization;

namespace ShowUp.Core.Tracking;

/// <summary>
/// Days off because the user was sick, hurt or away (docs/breaks.md): the program waits, so nothing on them is missed or a
/// strike. Why is never stored.
/// </summary>
/// <param name="Until">The last day off; null while it's open.</param>
/// <param name="AfterShifts">How many schedule shifts came before it: the calendar applies both in the order they were made.</param>
public sealed record ScheduleBreak(DateOnly From, DateOnly? Until, int AfterShifts = 0)
{
    /// <summary>How far back a break can start.</summary>
    public const int MaxDaysBack = 7;

    /// <summary>The longest break with an end; an open one has no limit.</summary>
    public const int MaxDays = 365;

    /// <summary>What a synced break holds once it was taken back.</summary>
    public const string Removed = "removed";

    public bool Covers(DateOnly date) => date >= From && (Until is not { } until || date <= until);

    public bool IsOver(DateOnly today) => Until < today;

    /// <summary>How many days it holds the program back as of today; an open one grows by a day at midnight.</summary>
    public int DaysOn(DateOnly today) => Math.Max(0, (Until ?? today).DayNumber - From.DayNumber + 1);

    /// <summary>Which day of the break it is; a planned one counts up like an open one.</summary>
    public int DaysOff(DateOnly today) => (IsOver(today) ? this : this with { Until = null }).DaysOn(today);

    /// <summary>"739941;1", the last day off and <see cref="AfterShifts"/>; "-;1" while open.</summary>
    public string Format() =>
        string.Create(CultureInfo.InvariantCulture, $"{(Until is { } until ? until.DayNumber.ToString(CultureInfo.InvariantCulture) : "-")};{AfterShifts}");

    /// <summary>Null for a removed or unreadable one.</summary>
    public static ScheduleBreak? Parse(string from, string value)
    {
        if (value.Split(';') is not [var until, var after] || DayOf(from) is not { } start
            || !int.TryParse(after, NumberStyles.None, CultureInfo.InvariantCulture, out var afterShifts))
        {
            return null;
        }

        return until == "-" ? new(start, null, afterShifts)
            : DayOf(until) is { } end && end >= start ? new(start, end, afterShifts)
            : null;
    }

    /// <summary>Oldest first. Two offline devices can take overlapping breaks; the one that starts earlier counts.</summary>
    public static IReadOnlyList<ScheduleBreak> Merge(IEnumerable<ScheduleBreak> breaks)
    {
        List<ScheduleBreak> merged = [];
        foreach (var next in breaks.OrderBy(b => b.From))
        {
            if (merged.Count == 0 || merged[^1].Until < next.From)
            {
                merged.Add(next);
            }
        }

        return merged;
    }

    private static DateOnly? DayOf(string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var day) && day <= DateOnly.MaxValue.DayNumber
            ? DateOnly.FromDayNumber(day)
            : null;
}

/// <summary>What a break can cover now, over all running programs.</summary>
/// <param name="Earliest">The first day it can start: at most a week back, and after the last crossed day.</param>
/// <param name="Latest">Today, or tomorrow when today is crossed off already.</param>
/// <param name="Missed">Days with a missed workout a backdated break would excuse, oldest first.</param>
/// <param name="ForgivesOneAWeek">A lenient program is running: a skipped day a week costs nothing.</param>
/// <param name="StrikesLeft">
/// Only for a program that struck out: the strikes that stay with a break from and until these days. Three, and it stays ended.
/// </param>
public sealed record BreakOffer(
    DateOnly Today,
    DateOnly Earliest,
    DateOnly Latest,
    IReadOnlyList<DateOnly> Missed,
    int EarlierBreaks,
    int EarlierDays,
    bool ForgivesOneAWeek,
    Func<DateOnly, DateOnly?, int>? StrikesLeft = null);

/// <summary>What taking a break changed, to take it back right after.</summary>
public sealed record BreakUndo(IReadOnlyDictionary<string, string> Written, int Crosses);
