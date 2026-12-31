namespace ShowUp.Core.Tracking;

public sealed class EnrollmentCalendar
{
    private readonly DateOnly _startDate;
    private readonly DateOnly[] _dates;

    public EnrollmentCalendar(DateOnly startDate, int dayCount, IReadOnlyList<ScheduleShift> shifts)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(dayCount, 1);
        ArgumentNullException.ThrowIfNull(shifts);

        _startDate = startDate;
        Shifts = shifts;
        _dates = new DateOnly[dayCount];
        for (int i = 0; i < dayCount; i++)
        {
            _dates[i] = startDate.AddDays(i);
        }

        foreach (ScheduleShift shift in shifts)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(shift.Days, 1, nameof(shifts));

            for (int i = 0; i < _dates.Length; i++)
            {
                if (_dates[i] >= shift.FromDate)
                {
                    _dates[i] = _dates[i].AddDays(shift.Days);
                }
            }
        }
    }

    public int DayCount => _dates.Length;

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<ScheduleShift> Shifts { get; }

    /// <summary>The same schedule before its latest shift; null when it was never shifted.</summary>
    public EnrollmentCalendar? WithoutLatestShift() => Shifts.Count == 0 ? null : new(_startDate, DayCount, [.. Shifts.Take(Shifts.Count - 1)]);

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
}
