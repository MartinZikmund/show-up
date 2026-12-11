namespace ShowUp.Core.ViewModels;

public enum CatchUpChoice
{
    All,
    UpTo,
    None,
}

/// <summary>State of the "how far have you got?" prompt for a program started in the past.</summary>
public sealed partial class CatchUpDialogViewModel : ObservableObject
{
    public CatchUpDialogViewModel(int pastDays)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pastDays, 1);
        PastDays = pastDays;
        UpToDay = pastDays;
        Choice = CatchUpChoice.All;
    }

    /// <summary>Days of the program before today; the last of them is yesterday.</summary>
    public int PastDays { get; }

    public int TodayDayNumber => PastDays + 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUpTo), nameof(CanConfirm), nameof(DaysToMark))]
    public partial CatchUpChoice Choice { get; set; }

    /// <summary>The number box's value (NaN when cleared); editing it picks <see cref="CatchUpChoice.UpTo"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm), nameof(DaysToMark))]
    public partial double UpToDay { get; set; }

    public bool IsUpTo => Choice == CatchUpChoice.UpTo;

    public bool CanConfirm => Choice != CatchUpChoice.UpTo || IsValidDay;

    public int DaysToMark => Choice switch
    {
        CatchUpChoice.All => PastDays,
        CatchUpChoice.UpTo when IsValidDay => (int)UpToDay,
        _ => 0,
    };

    // Whole days only: a typed 2.5 is refused, not rounded.
    private bool IsValidDay => double.IsInteger(UpToDay) && UpToDay >= 1 && UpToDay <= PastDays;

    partial void OnUpToDayChanged(double value) => Choice = CatchUpChoice.UpTo;
}
