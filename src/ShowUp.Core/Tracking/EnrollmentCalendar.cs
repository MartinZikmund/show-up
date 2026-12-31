namespace ShowUp.Core.Tracking;

public sealed class EnrollmentCalendar
{
    private readonly DateOnly _startDate;
    private readonly DateOnly? _today;
    private readonly DateOnly[] _dates;

    /// <param name="breaks">Oldest first, not overlapping (<see cref="ScheduleBreak.Merge"/>).</param>
    /// <param name="today">How far an open break reaches so far; needed only with breaks.</param>
    public EnrollmentCalendar(
        DateOnly startDate, int dayCount, IReadOnlyList<ScheduleShift> shifts, IReadOnlyList<ScheduleBreak>? breaks = null, DateOnly? today = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(dayCount, 1);
        ArgumentNullException.ThrowIfNull(shifts);

        _startDate = startDate;
        _today = today;
        Shifts = shifts;
        Breaks = breaks ?? [];
        _dates = new DateOnly[dayCount];
        for (int i = 0; i < dayCount; i++)
        {
            _dates[i] = startDate.AddDays(i);
        }

        for (int made = 0; made <= shifts.Count; made++)
        {
            foreach (var pause in Breaks.Where(b => Math.Min(b.AfterShifts, shifts.Count) == made))
            {
                Move(pause.From, pause.DaysOn(today ?? pause.From));
            }

            if (made < shifts.Count)
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(shifts[made].Days, 1, nameof(shifts));
                Move(shifts[made].FromDate, shifts[made].Days);
            }
        }
    }

    public int DayCount => _dates.Length;

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<ScheduleShift> Shifts { get; }

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<ScheduleBreak> Breaks { get; }

    /// <summary>The break that is on, or starts tomorrow; null when there is none.</summary>
    public ScheduleBreak? CurrentBreak => _today is { } today && Breaks.LastOrDefault() is { } last && !last.IsOver(today) ? last : null;

    /// <summary>
    /// The same schedule before its latest shift; null when it was never shifted, or a break came after that shift and
    /// counts on it.
    /// </summary>
    public EnrollmentCalendar? WithoutLatestShift() =>
        Shifts.Count == 0 || Breaks.Any(b => b.AfterShifts >= Shifts.Count)
            ? null
            : new(_startDate, DayCount, [.. Shifts.Take(Shifts.Count - 1)], Breaks, _today);

    public DateOnly EndDate => _dates[^1];

    public DateOnly DateOf(int dayIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dayIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(dayIndex, _dates.Length);
        return _dates[dayIndex];
    }

    public int? DayIndexOn(DateOnly date)
    {
        int index = Array.IndexOf(_dates, date);
        return index < 0 ? null : index;
    }

    public bool IsOnBreak(DateOnly date) => Breaks.Any(b => b.Covers(date));

    private void Move(DateOnly from, int days)
    {
        for (int i = 0; i < _dates.Length; i++)
        {
            if (_dates[i] >= from)
            {
                _dates[i] = _dates[i].AddDays(days);
            }
        }
    }
}
