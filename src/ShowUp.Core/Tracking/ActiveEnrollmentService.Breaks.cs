using System.Globalization;
using Microsoft.Extensions.Logging;
using ShowUp.Core.Entitlements;
using ShowUp.Core.Storage;

namespace ShowUp.Core.Tracking;

/// <summary>Breaks (docs/breaks.md): a person is sick or away, not a program, so one break covers every running program.</summary>
public sealed partial class ActiveEnrollmentService
{
    /// <summary>Synced, one per program and first day off: "break:{enrollment}:{day number}" holds <see cref="ScheduleBreak.Format"/>.</summary>
    public const string BreakPrefix = "break:";

    private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    public async Task<BreakOffer?> GetBreakOfferAsync()
    {
        var all = await GetAllAsync();
        if (all.Any(a => a.Calendar.CurrentBreak is not null))
        {
            return null;
        }

        var today = Today;
        List<DateOnly> starts = [];
        SortedSet<DateOnly> missed = [];
        var lenient = false;
        foreach (var active in all)
        {
            if (await EarliestBreakAsync(active, today) is not { } earliest)
            {
                continue;
            }

            starts.Add(earliest);
            lenient |= active.Enrollment.Mode == TrackingMode.Lenient;
            missed.UnionWith((await StatusesAsync(active)).Where(d => d.Date >= earliest && d.IsMissed(today)).Select(d => d.Date));
        }

        if (starts.Count == 0)
        {
            return null;
        }

        var first = starts.Min();
        var (breaks, days) = EarlierBreaks(all, today);
        return new(today, first, first > today ? first : today, missed.ToArray(), breaks, days, lenient);
    }

    private static (int Count, int Days) EarlierBreaks(IEnumerable<ActiveEnrollment> programs, DateOnly today)
    {
        var earlier = programs.SelectMany(a => a.Calendar.Breaks).GroupBy(b => b.From).Select(g => g.Max(b => b.DaysOn(today))).ToList();
        return (earlier.Count, earlier.Sum());
    }

    public async Task<BreakUndo> TakeBreakAsync(DateOnly from, DateOnly? until)
    {
        var today = Today;
        ThrowIfOutOfRange(from, until, today);
        var all = await GetAllAsync();
        if (all.Any(a => a.Calendar.CurrentBreak is not null))
        {
            throw new InvalidOperationException("Already on a break.");
        }

        var written = await PlanBreakAsync(all, from, until, today);
        if (written.Count == 0)
        {
            throw new InvalidOperationException("No running program has a day the break could cover.");
        }

        await WriteBreaksAsync(written);
        return new(written, await CountCrossesAsync());
    }

    public async Task<BreakOffer?> GetStruckOutBreakOfferAsync(Guid failedEnrollmentId)
    {
        var today = Today;
        if (await ExcusableAsync(failedEnrollmentId, today) is not { } excusable)
        {
            return null;
        }

        var (failed, earliest, strikesLeft) = excusable;
        var missed = (await StatusesAsync(failed)).Where(d => d.Date >= earliest && d.IsMissed(today)).Select(d => d.Date).ToArray();
        var (breaks, days) = EarlierBreaks([failed, .. await GetAllAsync()], today);
        return new(
            today, earliest, today, missed, breaks, days, failed.Enrollment.Mode == TrackingMode.Lenient, (from, until) => strikesLeft(from, until).Count);
    }

    public async Task KeepStruckOutAsync(Guid failedEnrollmentId, DateOnly from, DateOnly? until)
    {
        var today = Today;
        ThrowIfOutOfRange(from, until, today);
        await _strikeGate.WaitAsync();
        try
        {
            if (await ExcusableAsync(failedEnrollmentId, today) is not { } excusable
                || excusable.StrikesLeft(from, until) is not { Count: < StrikeCalculator.Limit } left)
            {
                throw new InvalidOperationException($"Enrollment {failedEnrollmentId} stays struck out.");
            }

            var (failed, earliest, _) = excusable;
            var written = await PlanBreakAsync(await GetAllAsync(), from, until, today);
            var start = from > earliest ? from : earliest;
            written[BreakKey(failed.Id, start)] = new ScheduleBreak(start, until, failed.Calendar.Shifts.Count).Format();
            var marker = StruckOutShownPrefix + failed.Id.ToString("D");
            if (await _settings.GetAsync(marker) is not null)
            {
                written[marker] = StruckOutReopened;
            }

            // Together: reopened without its break, the missed days would stay missed and couldn't be excused any more
            if (!await _repository.ReopenFailedAsync(failed.Id, left, written))
            {
                throw new InvalidOperationException($"Enrollment {failedEnrollmentId} is not struck out any more.");
            }

            _logger.LogInformation("Enrollment {EnrollmentId} goes on after a break, with {Strikes} strikes.", failed.Id, left.Count);
            _preferences.SelectedEnrollmentId = failed.Id;
            NotifyChanged();
        }
        finally
        {
            _strikeGate.Release();
        }
    }

    // A struck-out program a break can still save, the first day it can start and the strikes each break would leave.
    private async Task<(ActiveEnrollment Failed, DateOnly Earliest, Func<DateOnly, DateOnly?, IReadOnlyList<int>> StrikesLeft)?> ExcusableAsync(
        Guid failedEnrollmentId, DateOnly today)
    {
        var running = await GetAllAsync();
        var history = await GetHistoryAsync();
        if (history.FirstOrDefault(e => e.Id == failedEnrollmentId) is not { Enrollment: { EndReason: EnrollmentEndReason.Failed, EndedAt: not null } } failed
            || StartedAgain(failed, history)
            || await _settings.GetAsync(StruckOutShownPrefix + failed.Id.ToString("D")) == StruckOutStartedAgain
            || running.Count >= FeatureGate.MaxActivePrograms(_entitlements.IsPro)
            || (failed.Program.IsCustom && !FeatureGate.CanUse(ProFeature.CustomSchedules, _entitlements.IsPro))
            || running.Any(a => a.Calendar.CurrentBreak is not null)
            || await EarliestBreakAsync(failed, today) is not { } earliest)
        {
            return null;
        }

        var workouts = (await _catalog.GetCatalogAsync()).WorkoutsById;
        var completions = await _repository.GetCompletionsAsync(failed.Id);
        var crossed = completions.Select(c => (c.DayIndex, c.SessionIndex)).ToHashSet();
        var lastStrike = StrikeState.ParseCarried(failed.Enrollment.StrikesAtEnd)
            .Where(day => day < failed.Calendar.DayCount)
            .Select(day => (DateOnly?)failed.Calendar.DateOf(day))
            .Max();
        var rules = TrackingRules.AtEnd(failed.Enrollment, _time, lastStrike: lastStrike);

        return StrikesLeft(earliest, null).Count < StrikeCalculator.Limit ? (failed, earliest, StrikesLeft) : null;

        // Counted again on the calendar with the break in it: the days it moved are strikes on other dates, or not at all
        IReadOnlyList<int> StrikesLeft(DateOnly from, DateOnly? until)
        {
            var before = failed.Calendar;
            var start = from > earliest ? from : earliest;
            IReadOnlyList<ScheduleBreak> breaks = until < start ? before.Breaks : [.. before.Breaks, new(start, until, before.Shifts.Count)];
            EnrollmentCalendar calendar = new(failed.Enrollment.StartDate, before.DayCount, before.Shifts, breaks, today);
            var days = ProgressCalculator.Build(failed.Track, workouts, calendar, crossed);
            return [.. StrikeCalculator.Of(days, completions, rules).Days.Select(d => d.DayIndex)];
        }
    }

    private static void ThrowIfOutOfRange(DateOnly from, DateOnly? until, DateOnly today)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(from, today.AddDays(-ScheduleBreak.MaxDaysBack));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(from, today.AddDays(1));
        if (until is { } end)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(end, from, nameof(until));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(end, from.AddDays(ScheduleBreak.MaxDays - 1), nameof(until));
        }
    }

    // What to store for each program the break can hold back.
    private async Task<Dictionary<string, string>> PlanBreakAsync(IReadOnlyList<ActiveEnrollment> programs, DateOnly from, DateOnly? until, DateOnly today)
    {
        Dictionary<string, string> written = [];
        foreach (var active in programs)
        {
            if (await EarliestBreakAsync(active, today) is not { } earliest)
            {
                continue;
            }

            var start = from > earliest ? from : earliest;
            if (until is null || until >= start)
            {
                written[BreakKey(active.Id, start)] = new ScheduleBreak(start, until, active.Calendar.Shifts.Count).Format();
            }
        }

        return written;
    }

    public async Task EndBreakAsync()
    {
        var today = Today;
        Dictionary<string, string> written = [];
        foreach (var active in await GetAllAsync())
        {
            if (active.Calendar.CurrentBreak is { } current)
            {
                written[BreakKey(active.Id, current.From)] = current.From >= today
                    ? ScheduleBreak.Removed
                    : (current with { Until = today.AddDays(-1) }).Format();
            }
        }

        if (written.Count > 0)
        {
            await WriteBreaksAsync(written);
        }
    }

    public async Task UndoBreakAsync(BreakUndo undo)
    {
        if (!await CanUndoBreakAsync(undo))
        {
            throw new InvalidOperationException("The break can't be taken back any more.");
        }

        await WriteBreaksAsync(undo.Written.Keys.ToDictionary(k => k, _ => ScheduleBreak.Removed));
    }

    public async Task<bool> CanUndoBreakAsync(BreakUndo undo)
    {
        ArgumentNullException.ThrowIfNull(undo);
        var stored = await _settings.GetByPrefixAsync(BreakPrefix);
        return undo.Written.All(w => stored.GetValueOrDefault(w.Key) == w.Value) && undo.Crosses == await CountCrossesAsync();
    }

    // A week back at most, never over a crossed day, an earlier break or a strike kept for good. Null when nothing is left to hold back.
    private async Task<DateOnly?> EarliestBreakAsync(ActiveEnrollment active, DateOnly today)
    {
        if (IsReadOnly(active))
        {
            return null;
        }

        var calendar = active.Calendar;
        var kept = (await _repository.GetCompletionsAsync(active.Id)).Select(c => c.DayIndex)
            .Concat(StrikeState.ParseCarried(active.Enrollment.StrikesCarried))
            .Where(day => day < calendar.DayCount)
            .DefaultIfEmpty(-1)
            .Max();
        DateOnly[] limits =
        [
            today.AddDays(-ScheduleBreak.MaxDaysBack),
            calendar.DateOf(0),
            kept < 0 ? DateOnly.MinValue : calendar.DateOf(kept).AddDays(1),
            calendar.Breaks.LastOrDefault()?.Until?.AddDays(1) ?? DateOnly.MinValue,
        ];
        var earliest = limits.Max();
        return earliest <= calendar.EndDate && earliest <= today.AddDays(1) ? earliest : null;
    }

    private async Task<int> CountCrossesAsync()
    {
        var count = 0;
        foreach (var active in await GetAllAsync())
        {
            count += (await _repository.GetCompletionsAsync(active.Id)).Count;
        }

        return count;
    }

    private async Task WriteBreaksAsync(IReadOnlyDictionary<string, string> values)
    {
        foreach (var (key, value) in values)
        {
            await _settings.SetAsync(key, value);
        }

        NotifyChanged();
    }

    private async Task ForgetBreaksAsync(Guid enrollmentId)
    {
        foreach (var (key, value) in await _settings.GetByPrefixAsync($"{BreakPrefix}{enrollmentId:D}:"))
        {
            if (value != ScheduleBreak.Removed)
            {
                await _settings.SetAsync(key, ScheduleBreak.Removed);
            }
        }
    }

    // Every stored break by program; an ended program's last one stops the day it ended.
    private async Task<ILookup<Guid, ScheduleBreak>> LoadBreaksAsync() =>
        (await _settings.GetByPrefixAsync(BreakPrefix))
            .Select(s => s.Key.Split(':') is [_, var id, var from] && Guid.TryParse(id, out var enrollment)
                ? (Id: enrollment, Break: ScheduleBreak.Parse(from, s.Value))
                : default)
            .Where(b => b.Break is not null)
            .ToLookup(b => b.Id, b => b.Break!);

    private EnrollmentCalendar CalendarOf(EnrollmentEntity enrollment, int dayCount, IReadOnlyList<ScheduleShift> shifts, IEnumerable<ScheduleBreak> breaks)
    {
        var merged = ScheduleBreak.Merge(breaks);
        if (enrollment.EndedAt is not { } endedAt)
        {
            return new(enrollment.StartDate, dayCount, shifts, merged, Today);
        }

        var ended = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(endedAt, _time.LocalTimeZone).DateTime);
        return new(
            enrollment.StartDate,
            dayCount,
            shifts,
            merged.Where(b => b.From <= ended).Select(b => b.Until is { } until && until <= ended ? b : b with { Until = ended }).ToArray(),
            ended);
    }

    private static string BreakKey(Guid enrollmentId, DateOnly from) =>
        string.Create(CultureInfo.InvariantCulture, $"{BreakPrefix}{enrollmentId:D}:{from.DayNumber}");
}
