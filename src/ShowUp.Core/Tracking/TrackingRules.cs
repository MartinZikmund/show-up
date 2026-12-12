using System.Globalization;
using ShowUp.Core.Storage;

namespace ShowUp.Core.Tracking;

/// <summary>
/// What strict and lenient mean for one enrollment at one moment: which days can be crossed, whether the schedule
/// can shift, and what the streak forgives (docs/tracking-modes.md). Calendar, Today, shifting and statistics all
/// ask this one type. Every day follows the mode that was on for its date.
/// </summary>
/// <param name="localNow">The local wall clock; the strict cut-off for yesterday is noon of it.</param>
/// <param name="strikesSince">Three strikes counts missed days from this date on (docs/three-strikes.md); null when it's off.</param>
/// <param name="zone">Turns a cross's moment into the local wall clock its day's strike cut-off is judged by; UTC when null.</param>
public sealed class TrackingRules(ModeTimeline modes, DateTime localNow, DayOfWeek firstDayOfWeek, DateOnly? strikesSince = null, TimeZoneInfo? zone = null)
{
    /// <summary>In strict mode yesterday can be crossed until this local time.</summary>
    public static readonly TimeSpan StrictYesterdayCutoff = TimeSpan.FromHours(12);

    public static TrackingRules For(ModeTimeline modes, TimeProvider time, CultureInfo? culture = null, DateOnly? strikesSince = null) =>
        new(modes, time.GetLocalNow().DateTime, (culture ?? CultureInfo.CurrentCulture).DateTimeFormat.FirstDayOfWeek, strikesSince, time.LocalTimeZone);

    public static TrackingRules For(EnrollmentEntity enrollment, TimeProvider time, CultureInfo? culture = null) =>
        For(ModeTimeline.Of(enrollment), time, culture, enrollment.StrikesSince);

    public static TrackingRules For(ActiveEnrollment enrollment, TimeProvider time) => For(enrollment.Enrollment, time);

    public ModeTimeline Modes { get; } = modes;

    public DateOnly Today { get; } = DateOnly.FromDateTime(localNow);

    /// <summary>The first date a missed day can be a strike; null when three strikes is off.</summary>
    public DateOnly? StrikesSince { get; } = strikesSince;

    public bool HasStrikes => StrikesSince is not null;

    /// <summary>
    /// When a day closes for three strikes, in either mode: noon local the next day (strict's cut-off; lenient gets the same
    /// "forgot to tick it last night" buffer). A day not crossed off by then is a miss for good, whatever happens later.
    /// </summary>
    public static DateTime StrikeCloseOf(DateOnly date) => date.AddDays(1).ToDateTime(TimeOnly.FromTimeSpan(StrictYesterdayCutoff));

    /// <summary>The day's strike cut-off has passed (now at or after it).</summary>
    public bool IsStrikeClosed(DateOnly date) => localNow >= StrikeCloseOf(date);

    /// <summary>Crossed by the day's strike cut-off, on the local wall clock.</summary>
    public bool CrossedInTime(DateOnly date, DateTimeOffset completedAt) =>
        TimeZoneInfo.ConvertTime(completedAt, zone ?? TimeZoneInfo.Utc).DateTime <= StrikeCloseOf(date);

    /// <summary>The mode in effect today.</summary>
    public TrackingMode Mode => Modes.On(Today);

    /// <summary>Strict never offers marking days done in bulk.</summary>
    public bool OffersCatchUp => Mode == TrackingMode.Lenient;

    public TrackingMode ModeOn(DateOnly date) => Modes.On(date);

    public bool CanCross(DateOnly date) =>
        CrossingPolicy.CanCross(date, Today) && (ModeOn(date) == TrackingMode.Lenient || IsStrictOpen(date));

    /// <summary>Not over yet: today, or a strict yesterday before noon. An open day doesn't break a streak.</summary>
    public bool IsOpen(DateOnly date) => date == Today || (ModeOn(date) == TrackingMode.Strict && IsStrictOpen(date));

    /// <summary>
    /// Strict (today's mode) refuses to shift while a strict training day behind today is missed for good. A strict
    /// yesterday before noon can still be crossed, so it doesn't block; switching to lenient lifts the block.
    /// </summary>
    public bool CanShift(IReadOnlyList<DayStatus> days) =>
        Mode != TrackingMode.Strict
        || !days.Any(d => d.Date < Today && ModeOn(d.Date) == TrackingMode.Strict && !d.CountsAsRest
            && d.Progress != DayProgress.Complete && !IsOpen(d.Date));

    /// <summary>Lenient forgives one missed training day per calendar week, starting on the culture's first day.</summary>
    public bool HasGrace(DateOnly date) => ModeOn(date) == TrackingMode.Lenient;

    public DateOnly WeekOf(DateOnly date) => date.AddDays(-((7 + (int)date.DayOfWeek - (int)firstDayOfWeek) % 7));

    /// <summary>When crossing rules next change on the wall clock: noon (a strict yesterday closes) or midnight.</summary>
    public static DateTime NextBoundary(DateTime localNow) =>
        localNow.TimeOfDay < StrictYesterdayCutoff ? localNow.Date + StrictYesterdayCutoff : localNow.Date.AddDays(1);

    /// <summary>Whether a noon or midnight lies between two local wall-clock times (a refresh is due).</summary>
    public static bool CrossedBoundary(DateTime fromLocal, DateTime toLocal) => toLocal >= NextBoundary(fromLocal);

    /// <summary>
    /// Real time until the next boundary in <paramref name="zone"/>. Converted through UTC, so a daylight saving change
    /// before it doesn't make a timer fire an hour early or late.
    /// </summary>
    public static TimeSpan UntilNextBoundary(DateTimeOffset now, TimeZoneInfo zone)
    {
        var next = DateTime.SpecifyKind(NextBoundary(TimeZoneInfo.ConvertTime(now, zone).DateTime), DateTimeKind.Unspecified);

        // A boundary inside a skipped hour happens when the clocks land after the gap.
        while (zone.IsInvalidTime(next))
        {
            next = next.AddMinutes(15);
        }

        var until = TimeZoneInfo.ConvertTimeToUtc(next, zone) - now.UtcDateTime;
        return until > TimeSpan.Zero ? until : TimeSpan.Zero;
    }

    private bool IsStrictOpen(DateOnly date) =>
        date == Today || (date == Today.AddDays(-1) && localNow.TimeOfDay < StrictYesterdayCutoff);
}
