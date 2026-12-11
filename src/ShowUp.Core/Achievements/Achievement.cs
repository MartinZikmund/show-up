namespace ShowUp.Core.Achievements;

public enum AchievementId
{
    FirstCross,
    FirstWeek,
    FirstPhase,
    FirstProgram,
    Streak7,
    Streak30,
    Streak100,
    PerfectPhase,
    Workouts10,
    Workouts50,
    Workouts100,
    Workouts500,
    Bonus10,
}

/// <param name="Glyph">A Segoe Fluent Icons code point.</param>
public sealed partial record AchievementDefinition(AchievementId Id, string Glyph)
{
    public string TitleKey => $"Achievement_{Id}_Title";

    public string DescriptionKey => $"Achievement_{Id}_Description";
}

/// <param name="EarnedOn">The local date the badge was first met; null while locked.</param>
public sealed record AchievementState(AchievementDefinition Definition, DateOnly? EarnedOn)
{
    public bool IsEarned => EarnedOn is not null;
}

public static class AchievementCatalog
{
    /// <summary>In the order the grid shows them.</summary>
    public static readonly IReadOnlyList<AchievementDefinition> All =
    [
        new(AchievementId.FirstCross, ""),
        new(AchievementId.FirstWeek, ""),
        new(AchievementId.FirstPhase, ""),
        new(AchievementId.FirstProgram, ""),
        new(AchievementId.Streak7, ""),
        new(AchievementId.Streak30, ""),
        new(AchievementId.Streak100, ""),
        new(AchievementId.PerfectPhase, ""),
        new(AchievementId.Workouts10, ""),
        new(AchievementId.Workouts50, ""),
        new(AchievementId.Workouts100, ""),
        new(AchievementId.Workouts500, ""),
        new(AchievementId.Bonus10, ""),
    ];

    public static AchievementDefinition Get(AchievementId id) => All.First(a => a.Id == id);
}
