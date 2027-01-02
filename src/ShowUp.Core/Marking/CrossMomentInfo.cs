using ShowUp.Core.Achievements;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Marking;

/// <param name="LogResults">Opens "Log your results" once the moment is dismissed; null when the workout has nothing to log.</param>
/// <param name="Milestone">The week, phase or program this cross completed, if any.</param>
/// <param name="Achievements">The badges this cross earns; empty or null when it earns none.</param>
/// <param name="Finish">Ends the program as finished; offered only when this cross completed it.</param>
/// <param name="StartAgain">
/// Set only for the "Struck out" moment (docs/three-strikes.md): the day is the third strike, nothing is drawn, and this
/// starts the program again. Like finishing, the moment waits for an answer.
/// </param>
/// <param name="Excuse">
/// "I was sick or away" on the "Struck out" moment; called just before the moment closes. Null when no break could save the program.
/// </param>
/// <param name="EnrollmentId">The program the day belongs to.</param>
/// <param name="IsToday">Today's cross can be drawn on the photo.</param>
/// <param name="Inks">The day's drawn crosses (<see cref="InkCodec"/> JSON), when this one was drawn somewhere else already.</param>
/// <param name="SessionIndex">The workout of the day that is being crossed.</param>
public sealed record CrossMomentInfo(
    int DayNumber,
    int TotalDays,
    string Title,
    int StrokesBefore,
    int StrokesAfter,
    int Seed,
    int SessionsDone,
    int SessionsRequired,
    int CurrentStreak,
    Func<Task>? LogResults = null,
    Milestone? Milestone = null,
    Func<Task>? Finish = null,
    IReadOnlyList<AchievementDefinition>? Achievements = null,
    Func<Task>? StartAgain = null,
    Guid EnrollmentId = default,
    bool IsToday = false,
    IReadOnlyList<string>? Inks = null,
    int SessionIndex = 0,
    Action? Excuse = null)
{
    /// <summary>More than an ordinary cross: a week, phase or program finished, or a badge earned.</summary>
    public bool IsCelebration => Milestone is not null || Finish is not null || Achievements is { Count: > 0 };

    public bool IsStruckOut => StartAgain is not null;
}
