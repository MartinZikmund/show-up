using System.Globalization;
using ShowUp.Core.Localization;
using ShowUp.Core.Services;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.ViewModels;

public enum BreakReason
{
    None,
    Sick,
    Away,

    /// <summary>The honest answer that gets a nudge instead of a break.</summary>
    NotFeelingLikeIt,
}

/// <summary>
/// "Take a break": why, from when, back when. Misusing it takes a lie: only sick or away starts a break, and excusing workouts
/// already missed also takes the user's word. The reason stays in the dialog; it's never stored.
/// </summary>
public sealed partial class BreakDialogViewModel : ObservableObject
{
    private readonly BreakOffer _offer;
    private readonly IStringLocalizer _localizer;

    public BreakDialogViewModel(BreakOffer offer, IStringLocalizer localizer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        _offer = offer;
        _localizer = localizer;
        FromDays = Enumerable.Range(0, offer.Latest.DayNumber - offer.Earliest.DayNumber + 1)
            .Select(back => NameOf(offer.Latest.AddDays(-back)))
            .ToArray();
        if (IsStruckOut)
        {
            // Comes up after the fact: most likely sick since the first missed day and back today
            From = offer.Missed.DefaultIfEmpty(offer.Latest).First();
            KnowsReturn = true;
        }
        else
        {
            From = offer.Latest;
            FirstDayBack = EarliestReturn;
        }
    }

    /// <summary>The days it can start, newest first: "Today", "Yesterday", "Tue Dec 29".</summary>
    public IReadOnlyList<string> FromDays { get; }

    public int FromIndex
    {
        get => _offer.Latest.DayNumber - From.DayNumber;
        set
        {
            // -1 is a list that lost its selection, not a choice
            if (value >= 0 && value < FromDays.Count)
            {
                From = _offer.Latest.AddDays(-value);
            }
        }
    }

    public DateOnly EarliestReturn => From.AddDays(1);

    public DateOnly LatestReturn => From.AddDays(ScheduleBreak.MaxDays);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPlan), nameof(ShowsPepTalk), nameof(WordText), nameof(CanConfirm))]
    public partial BreakReason Reason { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FromIndex), nameof(NeedsWord), nameof(MissedText), nameof(StaysStruckOut), nameof(CanConfirm), nameof(EarliestReturn), nameof(LatestReturn))]
    public partial DateOnly From { get; set; }

    /// <summary>Off: the break stays open until the user says they're back.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsWord), nameof(MissedText), nameof(StaysStruckOut), nameof(CanConfirm))]
    public partial bool KnowsReturn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsWord), nameof(MissedText), nameof(StaysStruckOut), nameof(CanConfirm))]
    public partial DateOnly FirstDayBack { get; set; }

    /// <summary>"I was sick or injured on these days": ticked by the user, asked again when the days or the reason change.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    public partial bool GivesWord { get; set; }

    public bool ShowsPlan => Reason is BreakReason.Sick or BreakReason.Away;

    public bool ShowsPepTalk => Reason == BreakReason.NotFeelingLikeIt;

    public bool ForgivesOneAWeek => _offer.ForgivesOneAWeek && !IsStruckOut;

    /// <summary>It's about a program three strikes ended: the break decides whether it goes on.</summary>
    public bool IsStruckOut => _offer.StrikesLeft is not null;

    /// <summary>Even with these days off three strikes stay, so the program stays ended.</summary>
    public bool StaysStruckOut => _offer.StrikesLeft?.Invoke(From, Until) >= StrikeCalculator.Limit;

    /// <summary>The break would excuse workouts that are missed already.</summary>
    public bool NeedsWord => Missed.Count > 0;

    /// <summary>"3 missed workouts will wait for you: Tue 11/17, Wed 11/18, Thu 11/19".</summary>
    public string MissedText => Missed is { Count: > 0 } missed
        ? _localizer[PluralForms.KeyFor(CultureInfo.CurrentUICulture, "BreakMissed", missed.Count), missed.Count, string.Join(", ", missed.Select(DayName))].Value
        : "";

    public string WordText => Reason switch
    {
        BreakReason.Sick => _localizer["BreakWordSick"].Value,
        BreakReason.Away => _localizer["BreakWordAway"].Value,
        _ => "",
    };

    /// <summary>"2 breaks so far, 9 days", a plain count of what's behind; empty before the first one.</summary>
    public string EarlierText => _offer.EarlierBreaks == 0 ? ""
        : _localizer[PluralForms.KeyFor(CultureInfo.CurrentUICulture, "BreakEarlier", _offer.EarlierBreaks), _offer.EarlierBreaks, _offer.EarlierDays].Value;

    public bool CanConfirm => ShowsPlan && (!NeedsWord || GivesWord) && !StaysStruckOut;

    public BreakAnswer? Answer => CanConfirm ? new(From, Until) : null;

    private DateOnly? Until => KnowsReturn ? FirstDayBack.AddDays(-1) : null;

    private List<DateOnly> Missed => [.. _offer.Missed.Where(d => d >= From && (!KnowsReturn || d < FirstDayBack))];

    partial void OnReasonChanged(BreakReason value) => GivesWord = false;

    partial void OnFromChanged(DateOnly value)
    {
        GivesWord = false;

        // Whoever was sick last week is most likely back today
        FirstDayBack = EarliestReturn > _offer.Today ? EarliestReturn : _offer.Today;
    }

    partial void OnKnowsReturnChanged(bool value) => GivesWord = false;

    partial void OnFirstDayBackChanged(DateOnly value)
    {
        GivesWord = false;
        if (value < EarliestReturn)
        {
            FirstDayBack = EarliestReturn;
        }
    }

    private string NameOf(DateOnly date) => (date.DayNumber - _offer.Today.DayNumber) switch
    {
        1 => _localizer["BreakTomorrow"].Value,
        0 => _localizer["BreakToday"].Value,
        -1 => _localizer["BreakYesterday"].Value,
        _ => DayName(date),
    };

    private static string DayName(DateOnly date) => $"{date.ToString("ddd", CultureInfo.CurrentCulture)} {date.ToShortDayMonth()}";
}
