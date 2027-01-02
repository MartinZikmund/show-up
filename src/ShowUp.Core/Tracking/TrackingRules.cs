using System.Globalization;
using ShowUp.Core.Storage;

namespace ShowUp.Core.Tracking;

/// <summary>
/// What strict and lenient mean for one enrollment at one moment: which days can be crossed, whether the schedule
/// can shift, and what the streak forgives (docs/tracking-modes.md). Calendar, Today, shifting and statistics all
/// ask this one type. Every day follows the mode that was on for its date.
/// </summary>
/// <param name="localNow">The local wall clock; the strict cut-off for yesterday is noon of it.</param>
/// <param name="firstDayOfWeek">Where a lenient week (its grace day) starts: the program's stored week start, else the culture's.</param>
/// <param name="strikes">Three strikes for this program (docs/three-strikes.md); null when it's off.</param>
public sealed class TrackingRules(ModeTimeline modes, DateTime localNow, DayOfWeek firstDayOfWeek, StrikeState? strikes = null)
{
    /// <summary>In strict mode yesterday can be crossed until this local time.</summary>
    public static readonly TimeSpan StrictYesterdayCutoff = TimeSpan.FromHours(12);

    public TrackingRules(ModeTimeline modes, DateTime localNow, DayOfWeek firstDayOfWeek, DateOnly? strikesSince)
        : this(modes, localNow, firstDayOfWeek, strikesSince is { } since ? new StrikeState(since) : null)
    {
    }

    public static TrackingRules For(ModeTimeline modes, TimeProvider time, CultureInfo? culture = null, DateOnly? strikesSince = null) =>
        new(modes, time.GetLocalNow().DateTime, (culture ?? CultureInfo.CurrentCulture).DateTimeFormat.FirstDayOfWeek, strikesSince);

    /// <summary>The program's own week start when it has one, so every device judges a lenient week alike.</summary>
    public static TrackingRules For(EnrollmentEntity enrollment, TimeProvider time, CultureInfo? culture = null) =>
        new(
            ModeTimeline.Of(enrollment),
            time.GetLocalNow().DateTime,
            enrollment.WeekStart ?? (culture ?? CultureInfo.CurrentCulture).DateTimeFormat.FirstDayOfWeek,
            StrikeState.Of(enrollment));

    public static TrackingRules For(ActiveEnrollment enrollment, TimeProvider time) => For(enrollment.Enrollment, time);

    /// <summary>
    /// The rules as they stood when the program ended (now while it runs), so days after its end never count. The last day that
    /// struck it out is closed here too, even on a device further west where the end was still before that day's cut-off.
    /// </summary>
    public static TrackingRules AtEnd(ActiveEnrollment program, TimeProvider time, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        var (enrollment, calendar) = (program.Enrollment, program.Calendar);
        var now = time.GetLocalNow().DateTime;
        var end = enrollment.EndedAt is { } ended ? TimeZoneInfo.ConvertTime(ended, time.LocalTimeZone).DateTime : now;
        end = end < now ? end : now;
        var closedUntil = StrikeState.ParseCarried(enrollment.StrikesAtEnd)
            .Where(day => day < calendar.DayCount)
            .Select(day => StrikeCloseOf(calendar.DateOf(day)))
            .Append(end)
            .Max();
        return new(
            ModeTimeline.Of(enrollment),
            closedUntil,
            enrollment.WeekStart ?? (culture ?? CultureInfo.CurrentCulture).DateTimeFormat.FirstDayOfWeek,
            StrikeState.Of(enrollment));
    }

    public ModeTimeline Modes { get; } = modes;

    public DateOnly Today { get; } = DateOnly.FromDateTime(localNow);

    public DayOfWeek FirstDayOfWeek { get; } = firstDayOfWeek;

    public StrikeState? Strikes { get; } = strikes;

    /// <summary>The first date a missed day can be a strike; null when three strikes is off.</summary>
    public DateOnly? StrikesSince => Strikes?.Since;

    public bool HasStrikes => Strikes is not null;

    /// <summary>
    /// When a day closes for three strikes, in either mode: noon local the next day (strict's cut-off; lenient gets the same
    /// "forgot to tick it last night" buffer). A day not crossed off by then is a miss for good, whatever happens later.
    /// </summary>
    public static DateTime StrikeCloseOf(DateOnly date) => date.AddDays(1).ToDateTime(TimeOnly.FromTimeSpan(StrictYesterdayCutoff));

    /// <summary>The day's strike cut-off has passed (now at or after it).</summary>
    public bool IsStrikeClosed(DateOnly date) => localNow >= StrikeCloseOf(date);

    /// <summary>
    /// Crossed by the day's strike cut-off on the crossing device's own wall clock (its stored offset), so the answer doesn't
    /// depend on where the strikes are counted. A backfilled cross was done before the app; a cross from before offsets were
    /// stored gets the benefit of the doubt when it was made by the next day.
    /// </summary>
    public static bool CrossedInTime(DateOnly date, CompletedSession cross)
    {
        ArgumentNullException.ThrowIfNull(cross);
        if (cross.Backfilled)
        {
            return true;
        }

        return cross.OffsetMinutes is { } offset
            ? cross.CompletedAt.UtcDateTime.AddMinutes(offset) <= StrikeCloseOf(date)
            : cross.CompletedOn <= date.AddDays(1);
    }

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

    /// <summary>
    /// Whether the latest shift can be taken back: none of the days it moved is crossed, and none would land on a date
    /// that is already closed, where it would be missed for good or a strike.
    /// </summary>
    public bool CanRemoveLatestShift(EnrollmentCalendar calendar, IReadOnlyList<DayStatus> days)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        return calendar.WithoutLatestShift() is { } before && days.All(d => before.DateOf(d.DayIndex) is var date
            && (date == d.Date || (d.CompletedSessions.Count == 0 && (d.CountsAsRest || date >= Today || IsStillOpen(date)))));

        bool IsStillOpen(DateOnly date) => CanCross(date) && !(HasStrikes && IsStrikeClosed(date));
    }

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
