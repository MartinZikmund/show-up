namespace ShowUp.Core.Tracking;

public sealed record ScheduleShift(DateOnly FromDate, int Days)
{
    public const int MaxDays = 30;

    /// <summary>
    /// What a shift box should hold for <paramref name="value"/>: whole days (half away from zero) within 1 to
    /// <see cref="MaxDays"/>, so the box's value always matches the whole number its formatter shows. NaN (cleared) stays NaN.
    /// </summary>
    public static double Coerce(double value) =>
        double.IsNaN(value) ? value : Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 1, MaxDays);

    /// <summary>The whole number of days (1 to <see cref="MaxDays"/>) a shift box holds; null for anything else, 2.5 included.</summary>
    public static int? DaysFrom(double value) => double.IsInteger(value) && value is >= 1 and <= MaxDays ? (int)value : null;
}
