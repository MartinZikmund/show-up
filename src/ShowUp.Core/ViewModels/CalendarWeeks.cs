using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using ShowUp.Core.Catalog;
using ShowUp.Core.Localization;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.ViewModels;

/// <summary>Groups a program's days into calendar rows and keeps the rows' texts current; shared by the calendar and a past program.</summary>
internal static class CalendarWeeks
{
    public static IEnumerable<CalendarWeekViewModel> Build(
        ProgramTrack track, IReadOnlyList<CalendarDayViewModel> days, IStringLocalizer localizer, IRelayCommand<CalendarWeekViewModel>? openCommand = null)
    {
        string? previousPhase = null;
        foreach (var week in days.GroupBy(d => track.Locate(d.DayIndex) is var l ? (l.PhaseName, l.WeekNumber) : default))
        {
            var (phase, number) = week.Key;
            string label = localizer["CalendarWeekFormat", number].Value;

            bool namedLikeItsWeek = PhaseNaming.RepeatsWeekLabel(phase, label, number);
            bool showsPhase = phase != previousPhase && !namedLikeItsWeek;
            yield return new CalendarWeekViewModel(phase, number, showsPhase, label, localizer["CalendarOpenWeekFormat", number].Value, openCommand, [.. week]);
            previousPhase = phase;
        }
    }

    public static void Update(IReadOnlyList<CalendarWeekViewModel> weeks, IStringLocalizer localizer, EnrollmentCalendar calendar, DateOnly today)
    {
        var breaks = calendar.Breaks.Where(b => b.DaysOn(today) > 0).ToLookup(b => WeekAfter(weeks, b.Until ?? today));
        CalendarWeekViewModel? phaseStart = null;
        string? phaseName = null;
        List<CalendarDayViewModel> phaseDays = [];
        foreach (var week in weeks)
        {
            // A phase named like its week has no header to count in
            if (week.IsPhaseStart || week.PhaseName != phaseName)
            {
                (phaseStart, phaseName, phaseDays) = (week.IsPhaseStart ? week : null, week.PhaseName, []);
            }

            IReadOnlyList<CalendarDayViewModel> training = [.. week.Days.Where(d => !d.IsRestDay)];
            if (!week.TrainingDays.SequenceEqual(training))
            {
                week.TrainingDays = training;
            }

            week.BreakText = string.Join(" · ", breaks[week].Select(b => BreakText.Of(b, today, localizer)));
            week.DoneText = DoneOf(training, localizer);
            week.IsCurrent = week.Days.Any(d => d.IsToday);
            IReadOnlyList<string> weekdays = [.. week.Days.Select(d => d.WeekdayLabel)];
            if (!week.WeekdayLabels.SequenceEqual(weekdays))
            {
                week.WeekdayLabels = weekdays;
            }

            phaseDays.AddRange(training);
            phaseStart?.PhaseDoneText = DoneOf(phaseDays, localizer);
        }
    }

    // Where a break shows: beside the first day after it
    private static CalendarWeekViewModel? WeekAfter(IReadOnlyList<CalendarWeekViewModel> weeks, DateOnly lastDayOff) =>
        weeks.FirstOrDefault(w => w.Days.Any(d => d.Date > lastDayOff));

    /// <summary>"26 of 40 done"; empty without a training day.</summary>
    public static string DoneOf(IReadOnlyList<CalendarDayViewModel> training, IStringLocalizer localizer) =>
        training.Count == 0 ? "" : localizer["CalendarDoneFormat", training.Count(d => d.IsComplete), training.Count].Value;

    /// <summary>Weekday names over the columns; none when a shift put the weeks on different weekdays.</summary>
    public static IReadOnlyList<string> HeadersOf(IReadOnlyList<CalendarWeekViewModel> weeks)
    {
        if (weeks.Count == 0 || weeks[0].Days.Count == 0)
        {
            return [];
        }

        var first = (int)weeks[0].Days[0].Date.DayOfWeek;
        return weeks.All(w => w.Days.Index().All(d => (int)d.Item.Date.DayOfWeek == (first + d.Index) % 7))
            ? [.. Enumerable.Range(0, 7).Select(i => CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)((first + i) % 7)))]
            : [];
    }
}
