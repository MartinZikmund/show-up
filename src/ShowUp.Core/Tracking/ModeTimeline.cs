using System.Globalization;
using ShowUp.Core.Storage;

namespace ShowUp.Core.Tracking;

/// <summary>How forgiving a program is about missed days (docs/tracking-modes.md). Stored as an int: never reorder.</summary>
public enum TrackingMode
{
    Lenient,
    Strict,
}

/// <summary>A mode that governed every date before <see cref="Until"/> (and from the previous period's end).</summary>
public readonly record struct ModePeriod(TrackingMode Mode, DateOnly Until);

/// <summary>
/// Which mode governed which dates. A switch applies from its day on; earlier days keep the mode they had, so a
/// missed strict day stays missed and a graced lenient day stays graced.
/// </summary>
public sealed record ModeTimeline(TrackingMode Current, IReadOnlyList<ModePeriod> Earlier)
{
    public static ModeTimeline Of(EnrollmentEntity enrollment) => Parse(enrollment.Mode, enrollment.ModeHistory);

    /// <summary>Strict chosen for a program already under way governs from today: the days before it were lived lenient.</summary>
    public static ModeTimeline Starting(TrackingMode mode, DateOnly startDate, DateOnly today) =>
        mode == TrackingMode.Strict && startDate < today
            ? new(TrackingMode.Strict, [new(TrackingMode.Lenient, today)])
            : new(mode, []);

    /// <summary>The day the current mode took over; null when it has applied all along.</summary>
    public DateOnly? CurrentSince => Earlier.Count == 0 ? null : Earlier[^1].Until;

    public TrackingMode On(DateOnly date)
    {
        foreach (var period in Earlier)
        {
            if (date < period.Until)
            {
                return period.Mode;
            }
        }

        return Current;
    }

    public ModeTimeline SwitchTo(TrackingMode mode, DateOnly from, DateOnly startDate)
    {
        if (mode == Current)
        {
            return this;
        }

        if (from <= startDate)
        {
            return new(mode, []);
        }

        List<ModePeriod> periods = [.. Earlier.Where(p => p.Until < from), new(On(from.AddDays(-1)), from)];

        // Neighbours with the same mode are one period; a last period in the new mode just extends it backwards.
        for (int i = periods.Count - 1; i > 0; i--)
        {
            if (periods[i].Mode == periods[i - 1].Mode)
            {
                periods.RemoveAt(i - 1);
            }
        }

        if (periods.Count > 0 && periods[^1].Mode == mode)
        {
            periods.RemoveAt(periods.Count - 1);
        }

        return new(mode, periods);
    }

    /// <summary>"untilDayNumber:mode;…", or null with no history (<see cref="EnrollmentEntity.ModeHistory"/>).</summary>
    public string? FormatHistory() =>
        Earlier.Count == 0
            ? null
            : string.Join(';', Earlier.Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Until.DayNumber}:{(int)p.Mode}")));

    /// <summary>Unreadable entries (a newer client's mode, a damaged value) are skipped rather than failing the program.</summary>
    public static ModeTimeline Parse(TrackingMode current, string? history)
    {
        List<ModePeriod> periods = [];
        foreach (var entry in (history ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = entry.Split(':');
            if (parts.Length == 2
                && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var dayNumber)
                && dayNumber >= DateOnly.MinValue.DayNumber && dayNumber <= DateOnly.MaxValue.DayNumber
                && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var mode)
                && Enum.IsDefined((TrackingMode)mode))
            {
                periods.Add(new((TrackingMode)mode, DateOnly.FromDayNumber(dayNumber)));
            }
        }

        return new(current, [.. periods.OrderBy(p => p.Until)]);
    }

    public bool Equals(ModeTimeline? other) =>
        other is not null && Current == other.Current && Earlier.SequenceEqual(other.Earlier);

    public override int GetHashCode() => HashCode.Combine(Current, Earlier.Count);
}
