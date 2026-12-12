namespace ShowUp.Core.Services;

/// <summary>Asked when a program starts in the past: which of the days before today were already done.</summary>
public interface ICatchUpPrompt
{
    /// <param name="pastDays">Days of the program before today (at least 1).</param>
    /// <returns>How many days from the start to mark as done (0 leaves them empty), or null when cancelled.</returns>
    Task<int?> AskAsync(string programName, int pastDays);
}
