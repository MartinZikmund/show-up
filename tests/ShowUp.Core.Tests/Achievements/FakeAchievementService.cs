using ShowUp.Core.Achievements;

namespace ShowUp.Core.Tests.Achievements;

internal sealed class FakeAchievementService : IAchievementService
{
    public List<AchievementState> States { get; } = [];

    /// <summary>What the next cross would earn; empty by default.</summary>
    public List<AchievementDefinition> NextCross { get; } = [];

    public bool Throws { get; set; }

    public List<(Guid Enrollment, int Day, int Session, DateOnly On)> Asked { get; } = [];

    public Task<IReadOnlyList<AchievementState>> GetAsync() => Task.FromResult<IReadOnlyList<AchievementState>>([.. States]);

    public Task<IReadOnlyList<AchievementDefinition>> NewlyEarnedByCrossAsync(Guid enrollmentId, int dayIndex, int sessionIndex, DateOnly on)
    {
        Asked.Add((enrollmentId, dayIndex, sessionIndex, on));
        return Throws
            ? Task.FromException<IReadOnlyList<AchievementDefinition>>(new InvalidOperationException("boom"))
            : Task.FromResult<IReadOnlyList<AchievementDefinition>>([.. NextCross]);
    }
}
