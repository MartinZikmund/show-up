using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Achievements;
using ShowUp.Core.Messages;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Achievements;

[TestClass]
public sealed class AchievementServiceTests
{
    // A Saturday.
    private static readonly DateOnly _today = new(2026, 11, 21);

    private readonly WeakReferenceMessenger _messenger = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeTrackingRepository _repository;
    private readonly FakeCatalogService _catalog = new(TestCatalog.Program("p", 1, "run", "run", "abs", "run", "run", "rest", "rest"));

    public AchievementServiceTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _repository = new(_time);
    }

    [TestMethod]
    public async Task NewlyEarnedByCross_FirstEverCross_EarnsTheFirstCrossBadge()
    {
        var enrollment = await _repository.EnrollAsync("p", 1, "t", _today.AddDays(-2));

        var earned = await Create().NewlyEarnedByCrossAsync(enrollment.Id, 0, 0, _today);

        earned.Select(a => a.Id).Should().Equal(AchievementId.FirstCross);
    }

    [TestMethod]
    public async Task NewlyEarnedByCross_AfterTheCrossIsWritten_DoesNotFireAgain()
    {
        var enrollment = await _repository.EnrollAsync("p", 1, "t", _today.AddDays(-2));
        var service = Create();

        (await service.NewlyEarnedByCrossAsync(enrollment.Id, 0, 0, _today)).Should().NotBeEmpty();
        await _repository.CrossSessionAsync(enrollment.Id, 0, 0, _today.AddDays(-2));
        _messenger.Send(new TrackingChangedMessage());

        (await service.NewlyEarnedByCrossAsync(enrollment.Id, 1, 0, _today)).Should().BeEmpty();
    }

    [TestMethod]
    public async Task NewlyEarnedByCross_RestSession_EarnsNothing()
    {
        var enrollment = await _repository.EnrollAsync("p", 1, "t", _today.AddDays(-9));

        // Day 5 is a rest day: the grid would never count it, so the preview must not either.
        var earned = await Create().NewlyEarnedByCrossAsync(enrollment.Id, 5, 0, _today);

        earned.Should().BeEmpty();
    }

    [TestMethod]
    public async Task NewlyEarnedByCross_ReadsTheHistoryOnceUntilSomethingChanges()
    {
        var enrollment = await _repository.EnrollAsync("p", 1, "t", _today.AddDays(-2));
        var service = Create();

        await service.NewlyEarnedByCrossAsync(enrollment.Id, 0, 0, _today);
        await _repository.CrossSessionAsync(enrollment.Id, 0, 0, _today.AddDays(-2));
        (await service.NewlyEarnedByCrossAsync(enrollment.Id, 1, 0, _today)).Should().NotBeEmpty("a stale snapshot still thinks nothing was crossed");

        _messenger.Send(new TrackingChangedMessage());

        (await service.NewlyEarnedByCrossAsync(enrollment.Id, 1, 0, _today)).Should().BeEmpty();
    }

    [TestMethod]
    public async Task NewlyEarnedByCross_DoesNotWriteAnything()
    {
        var enrollment = await _repository.EnrollAsync("p", 1, "t", _today.AddDays(-2));
        var service = Create();

        await service.NewlyEarnedByCrossAsync(enrollment.Id, 0, 0, _today);

        (await service.GetAsync()).Should().OnlyContain(a => !a.IsEarned);
    }

    [TestMethod]
    public async Task Get_BackfilledProgress_CountsTowardTotalsButNotFirstCross()
    {
        var enrollment = await _repository.EnrollAsync("p", 1, "t", _today.AddDays(-9));
        await _repository.BackfillAsync(enrollment.Id, [.. Enumerable.Range(0, 5).Select(i => new BackfillSession(i, 0, _today.AddDays(-9 + i)))]);
        for (int i = 0; i < 5; i++)
        {
            await _repository.LogBonusAsync(null, "Walk", _today.AddDays(-i), 20);
        }

        var states = await Create().GetAsync();

        states.Single(a => a.Definition.Id == AchievementId.Workouts10).EarnedOn.Should().Be(_today.AddDays(0));
        states.Single(a => a.Definition.Id == AchievementId.FirstCross).IsEarned.Should().BeFalse();
        states.Single(a => a.Definition.Id == AchievementId.Streak7).IsEarned.Should().BeFalse();
    }

    [TestMethod]
    public async Task Get_RestSessionsAreNotWorkouts()
    {
        var enrollment = await _repository.EnrollAsync("p", 1, "t", _today.AddDays(-9));
        await _repository.BackfillAsync(enrollment.Id, [new(5, 0, _today.AddDays(-4)), new(6, 0, _today.AddDays(-3))]);

        var states = await Create().GetAsync();

        states.Should().OnlyContain(a => !a.IsEarned);
    }

    [TestMethod]
    public async Task Get_FinishedProgram_EarnsFirstProgramAndFirstWeek()
    {
        var sessions = Enumerable.Range(0, 5).Select(i => new BackfillSession(i, 0, _today.AddDays(-30 + i))).ToList();
        await _repository.AddFinishedEnrollmentAsync("p", 1, "t", _today.AddDays(-30), _today.AddDays(-20), sessions);

        var states = await Create().GetAsync();

        states.Single(a => a.Definition.Id == AchievementId.FirstProgram).EarnedOn.Should().Be(_today.AddDays(-26));
        states.Single(a => a.Definition.Id == AchievementId.FirstWeek).IsEarned.Should().BeTrue();
    }

    private AchievementService Create() =>
        new(TestEnrollments.Create(_repository, _catalog, _messenger), _catalog, _time, _messenger);
}
