using System.Globalization;
using ShowUp.Core.Storage;

namespace ShowUp.Core.Tracking;

/// <summary>
/// Three strikes for one program (docs/three-strikes.md): days count from <see cref="Since"/>; while the program is read-only
/// (Pro lapsed) nothing counts from <see cref="PausedOn"/>; <see cref="Carried"/> are strike day indexes from before a pause,
/// kept for good.
/// </summary>
public sealed record StrikeState(DateOnly Since, DateOnly? PausedOn = null, IReadOnlyList<int>? Carried = null)
{
    public IReadOnlyList<int> CarriedDays => Carried ?? [];

    public static StrikeState? Of(EnrollmentEntity enrollment) =>
        enrollment.HasStrikes && enrollment.StrikesSince is { } since ? new(since, enrollment.StrikesPausedOn, ParseCarried(enrollment.StrikesCarried)) : null;

    /// <summary>"3;5", or null when there are none (<see cref="EnrollmentEntity.StrikesCarried"/>).</summary>
    public static string? FormatCarried(IEnumerable<int> dayIndexes)
    {
        var text = string.Join(';', dayIndexes.Distinct().Order().Select(d => d.ToString(CultureInfo.InvariantCulture)));
        return text.Length == 0 ? null : text;
    }

    /// <summary>Unreadable entries are skipped rather than failing the program.</summary>
    public static IReadOnlyList<int> ParseCarried(string? text) =>
    [
        .. (text ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var day) ? day : -1)
            .Where(day => day >= 0)
            .Distinct()
            .Order(),
    ];

    public bool Equals(StrikeState? other) =>
        other is not null && Since == other.Since && PausedOn == other.PausedOn && CarriedDays.SequenceEqual(other.CarriedDays);

    public override int GetHashCode() => HashCode.Combine(Since, PausedOn, CarriedDays.Count);
}
