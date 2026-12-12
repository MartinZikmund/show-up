using ShowUp.Core.Catalog;

namespace ShowUp.Core.Services;

public sealed record FinishedProgramEntry(WorkoutProgram Program, ProgramTrack Track, DateOnly StartDate, DateOnly EndDate);

/// <summary>The "add a program you finished" dialog: program, track, start and end date.</summary>
public interface IFinishedProgramDialog
{
    /// <returns>What to record, or null when cancelled.</returns>
    Task<FinishedProgramEntry?> ShowAsync();
}
