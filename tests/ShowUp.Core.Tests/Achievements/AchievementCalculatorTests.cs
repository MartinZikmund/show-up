using AwesomeAssertions;
using ShowUp.Core.Achievements;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Achievements;

[TestClass]
public sealed class AchievementCalculatorTests
{
    private static readonly DateOnly _start = new(2026, 1, 1);

    private static DateOnly Day(int offset) => _start.AddDays(offset);

    // One session a day, cross dated like the day unless told otherwise.
    private static CompletedSession Live(int day, int? on = null) => new(day, 0, Guid.NewGuid(), Day(on ?? day));

    // A cross made at a time of day, UTC; the calculator's default zone.
    private static CompletedSession At(int day, int on, int hour) =>
        new(day, 0, Guid.NewGuid(), Day(on), CompletedAt: new DateTimeOffset(Day(on).ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero));

    private static CompletedSession Back(int day, int? on = null) => new(day, 0, Guid.NewGuid(), Day(on ?? day), Backfilled: true);

    private static AchievementEnrollment Enroll(int days, IEnumerable<CompletedSession> completions, int[]? phases = null, int[]? rest = null, TrackingMode mode = TrackingMode.Lenient)
    {
        var shape = Enumerable.Range(0, days)
            .Select(i => new DayStatus(i, Day(i), 1, new HashSet<int>(), rest?.Contains(i) == true))
            .ToList();
        List<DaySpan> weeks = [];
        for (int start = 0; start < days; start += 7)
        {
            weeks.Add(new(start, Math.Min(start + 7, days)));
        }

        List<DaySpan> phaseSpans = [];
        int from = 0;
        foreach (var length in phases ?? [])
        {
            phaseSpans.Add(new(from, from + length));
            from += length;
        }

        return new(Guid.NewGuid(), shape, [.. completions], weeks, phaseSpans, new ModeTimeline(mode, []));
    }

    private static AchievementInput Input(AchievementEnrollment enrollment, params DateOnly[] bonus) => new([enrollment], bonus);

    private static DateOnly? Earned(AchievementInput input, AchievementId id) =>
        AchievementCalculator.Calculate(input).Single(a => a.Definition.Id == id).EarnedOn;

    [TestMethod]
    public void Calculate_NothingDone_EveryBadgeIsLockedInGridOrder()
    {
        var states = AchievementCalculator.Calculate(Input(Enroll(14, [])));

        states.Select(s => s.Definition.Id).Should().Equal(Enum.GetValues<AchievementId>());
        states.Should().OnlyContain(s => !s.IsEarned);
    }

    [TestMethod]
    public void FirstCross_EarnedOnTheDayOfTheEarliestLiveCross()
    {
        var input = Input(Enroll(14, [Live(3), Live(1), Live(2)]));

        Earned(input, AchievementId.FirstCross).Should().Be(Day(1));
    }

    [TestMethod]
    public void FirstCross_OnlyBackfilled_StaysLocked()
    {
        var input = Input(Enroll(14, [Back(0), Back(1)]));

        Earned(input, AchievementId.FirstCross).Should().BeNull();
    }

    [TestMethod]
    public void FirstCross_BackfilledThenLive_UsesTheLiveDay()
    {
        var input = Input(Enroll(14, [Back(0), Live(5)]));

        Earned(input, AchievementId.FirstCross).Should().Be(Day(5));
    }

    [TestMethod]
    [DataRow(AchievementId.Workouts10, 10)]
    [DataRow(AchievementId.Workouts50, 50)]
    [DataRow(AchievementId.Workouts100, 100)]
    [DataRow(AchievementId.Workouts500, 500)]
    public void WorkoutTotals_EarnedExactlyAtTheThreshold(AchievementId id, int threshold)
    {
        var below = Input(Enroll(threshold, Enumerable.Range(0, threshold - 1).Select(i => Live(i))));
        var at = Input(Enroll(threshold, Enumerable.Range(0, threshold).Select(i => Live(i))));

        Earned(below, id).Should().BeNull();
        Earned(at, id).Should().Be(Day(threshold - 1));
    }

    [TestMethod]
    public void WorkoutTotals_CountBackfilledAndBonusWorkouts()
    {
        var input = Input(
            Enroll(14, Enumerable.Range(0, 8).Select(i => Back(i))),
            Day(20),
            Day(21));

        Earned(input, AchievementId.Workouts10).Should().Be(Day(21));
        Earned(input, AchievementId.FirstCross).Should().BeNull();
    }

    [TestMethod]
    public void WorkoutTotals_DateIsTheTenthWorkoutInTimeOrderNotListOrder()
    {
        var input = Input(Enroll(30, Enumerable.Range(0, 10).Select(i => Live(i, on: 29 - i))));

        Earned(input, AchievementId.Workouts10).Should().Be(Day(29));
    }

    [TestMethod]
    public void WorkoutTotals_AddUpAcrossPrograms()
    {
        AchievementInput input = new(
            [
                Enroll(14, Enumerable.Range(0, 6).Select(i => Live(i))),
                Enroll(14, Enumerable.Range(0, 4).Select(i => Live(i, on: 10 + i))),
            ],
            []);

        Earned(input, AchievementId.Workouts10).Should().Be(Day(13));
    }

    [TestMethod]
    public void Bonus10_EarnedAtTheTenthBonusWorkout()
    {
        var nine = Input(Enroll(7, []), [.. Enumerable.Range(0, 9).Select(Day)]);
        var ten = Input(Enroll(7, []), [.. Enumerable.Range(0, 10).Select(Day)]);

        Earned(nine, AchievementId.Bonus10).Should().BeNull();
        Earned(ten, AchievementId.Bonus10).Should().Be(Day(9));
    }

    [TestMethod]
    [DataRow(AchievementId.Streak7, 7)]
    [DataRow(AchievementId.Streak30, 30)]
    [DataRow(AchievementId.Streak100, 100)]
    public void Streak_EarnedExactlyAtTheThreshold(AchievementId id, int days)
    {
        var below = Input(Enroll(days, Enumerable.Range(0, days - 1).Select(i => Live(i))));
        var at = Input(Enroll(days, Enumerable.Range(0, days).Select(i => Live(i))));

        Earned(below, id).Should().BeNull();
        Earned(at, id).Should().Be(Day(days - 1));
    }

    [TestMethod]
    public void Streak_Strict_BrokenRunThenALongOne_IsDatedWhenTheLongOneReachesTheThreshold()
    {
        var input = Input(Enroll(14, [Live(0), Live(1), .. Enumerable.Range(3, 7).Select(i => Live(i))], mode: TrackingMode.Strict));

        Earned(input, AchievementId.Streak7).Should().Be(Day(9));
    }

    [TestMethod]
    public void Streak_Lenient_ForgivesOneMissedDayAWeek_ThroughTheSharedStreakRules()
    {
        // Jan 1 2026 is a Thursday: the week of Monday Dec 29 holds days 0..3, so day 2 is its one grace day.
        var input = Input(Enroll(14, [Live(0), Live(1), .. Enumerable.Range(3, 7).Select(i => Live(i))]));

        Earned(input, AchievementId.Streak7).Should().Be(Day(7));
    }

    [TestMethod]
    public void Streak_RestDaysDoNotBreakIt()
    {
        var input = Input(Enroll(8, Enumerable.Range(0, 8).Where(i => i != 3).Select(i => Live(i)), rest: [3]));

        Earned(input, AchievementId.Streak7).Should().Be(Day(7));
    }

    [TestMethod]
    public void Streak_BackfilledDayInTheMiddle_DoesNotCount()
    {
        var days = Enumerable.Range(0, 7).Select(i => i == 3 ? Back(i) : Live(i));

        Earned(Input(Enroll(7, days)), AchievementId.Streak7).Should().BeNull();
    }

    [TestMethod]
    public void Streak_FullyBackfilledProgram_NeverEarnsAStreak()
    {
        var input = Input(Enroll(30, Enumerable.Range(0, 30).Select(i => Back(i))));

        Earned(input, AchievementId.Streak7).Should().BeNull();
        Earned(input, AchievementId.Streak30).Should().BeNull();
    }

    [TestMethod]
    public void Streak_LateCrossFillingTheGap_IsDatedWhenItWasMade()
    {
        var input = Input(Enroll(7, [.. Enumerable.Range(0, 6).Select(i => Live(i)), Live(6, on: 9)]));

        Earned(input, AchievementId.Streak7).Should().Be(Day(9));
    }

    [TestMethod]
    public void FirstWeek_NeedsEveryTrainingDay()
    {
        var six = Input(Enroll(14, Enumerable.Range(0, 6).Select(i => Live(i))));
        var seven = Input(Enroll(14, Enumerable.Range(0, 7).Select(i => Live(i))));

        Earned(six, AchievementId.FirstWeek).Should().BeNull();
        Earned(seven, AchievementId.FirstWeek).Should().Be(Day(6));
    }

    [TestMethod]
    public void FirstWeek_RestDaysAreNotRequired()
    {
        var input = Input(Enroll(14, Enumerable.Range(0, 5).Select(i => Live(i)), rest: [5, 6]));

        Earned(input, AchievementId.FirstWeek).Should().Be(Day(4));
    }

    [TestMethod]
    public void FirstWeek_FinishedLate_IsDatedByTheLastCross()
    {
        var input = Input(Enroll(7, [.. Enumerable.Range(0, 6).Select(i => Live(i)), Live(6, on: 12)]));

        Earned(input, AchievementId.FirstWeek).Should().Be(Day(12));
    }

    [TestMethod]
    public void FirstWeek_CountsBackfilledDays()
    {
        var input = Input(Enroll(7, Enumerable.Range(0, 7).Select(i => Back(i))));

        Earned(input, AchievementId.FirstWeek).Should().Be(Day(6));
    }

    [TestMethod]
    public void FirstPhase_NeedsAPhaseOfAMultiPhaseProgram()
    {
        var onePhase = Input(Enroll(14, Enumerable.Range(0, 14).Select(i => Live(i))));
        var twoPhases = Input(Enroll(14, Enumerable.Range(0, 7).Select(i => Live(i)), phases: [7, 7]));

        Earned(onePhase, AchievementId.FirstPhase).Should().BeNull();
        Earned(twoPhases, AchievementId.FirstPhase).Should().Be(Day(6));
    }

    [TestMethod]
    public void FirstProgram_EarnedWhenTheLastSessionIsCrossed()
    {
        var almost = Input(Enroll(14, Enumerable.Range(0, 13).Select(i => Live(i))));
        var done = Input(Enroll(14, Enumerable.Range(0, 14).Select(i => Live(i))));

        Earned(almost, AchievementId.FirstProgram).Should().BeNull();
        Earned(done, AchievementId.FirstProgram).Should().Be(Day(13));
    }

    [TestMethod]
    public void FirstProgram_StruckOut_NeverCountsAsFinished()
    {
        var failed = Input(Enroll(14, Enumerable.Range(0, 14).Select(i => Live(i))) with { Failed = true });

        Earned(failed, AchievementId.FirstProgram).Should().BeNull();
        Earned(failed, AchievementId.FirstWeek).Should().Be(Day(6), "the weeks it did cross still count");
    }

    [TestMethod]
    public void PerfectPhase_EveryDayCrossedOnItsDay_IsEarned()
    {
        var input = Input(Enroll(14, Enumerable.Range(0, 7).Select(i => Live(i)), phases: [7, 7]));

        Earned(input, AchievementId.PerfectPhase).Should().Be(Day(6));
    }

    [TestMethod]
    public void PerfectPhase_OneLateCross_SpoilsThatPhase()
    {
        var input = Input(Enroll(14, [.. Enumerable.Range(0, 6).Select(i => Live(i)), Live(6, on: 8)], phases: [7, 7]));

        Earned(input, AchievementId.FirstPhase).Should().Be(Day(8));
        Earned(input, AchievementId.PerfectPhase).Should().BeNull();
    }

    [TestMethod]
    public void PerfectPhase_LaterPhaseOnTime_StillEarns()
    {
        var input = Input(Enroll(14, [.. Enumerable.Range(0, 6).Select(i => Live(i)), Live(6, on: 8), .. Enumerable.Range(7, 7).Select(i => Live(i))], phases: [7, 7]));

        Earned(input, AchievementId.PerfectPhase).Should().Be(Day(13));
    }

    [TestMethod]
    public void PerfectPhase_BackfilledDays_DoNotCount_ButStillFinishThePhase()
    {
        var input = Input(Enroll(14, [.. Enumerable.Range(0, 6).Select(i => Live(i)), Back(6)], phases: [7, 7]));

        Earned(input, AchievementId.FirstPhase).Should().Be(Day(6));
        Earned(input, AchievementId.PerfectPhase).Should().BeNull();
    }

    [TestMethod]
    public void PerfectPhase_Strict_YesterdayBeforeNoon_IsInTime()
    {
        var input = Input(Enroll(14, [.. Enumerable.Range(0, 6).Select(i => Live(i)), At(6, on: 7, hour: 9)], phases: [7, 7], mode: TrackingMode.Strict));

        Earned(input, AchievementId.PerfectPhase).Should().Be(Day(7));
    }

    [TestMethod]
    public void PerfectPhase_Strict_YesterdayAfterNoon_IsTooLate()
    {
        var input = Input(Enroll(14, [.. Enumerable.Range(0, 6).Select(i => Live(i)), At(6, on: 7, hour: 13)], phases: [7, 7], mode: TrackingMode.Strict));

        Earned(input, AchievementId.PerfectPhase).Should().BeNull();
    }

    [TestMethod]
    public void PerfectPhase_Lenient_NextDayIsLateEvenBeforeNoon()
    {
        var input = Input(Enroll(14, [.. Enumerable.Range(0, 6).Select(i => Live(i)), At(6, on: 7, hour: 9)], phases: [7, 7]));

        Earned(input, AchievementId.PerfectPhase).Should().BeNull();
    }

    [TestMethod]
    public void WithCross_RestSession_LeavesTheHistoryAsItWas()
    {
        var enrollment = Enroll(14, [], rest: [3]) with { RestSessions = new HashSet<(int, int)> { (3, 0) } };
        var before = Input(enrollment);

        var after = before.WithCross(enrollment.Id, 3, 0, Day(3));

        after.Enrollments[0].Completions.Should().BeEmpty();
        AchievementCalculator.NewlyEarned(before, after).Should().BeEmpty();
    }

    [TestMethod]
    public void Calculate_FullYearOfTwoSessionDays_ScalesLinearly()
    {
        var small = Input(Year(91));
        var big = Input(Year(364));
        AchievementCalculator.Calculate(big);

        var smallTime = Time(() => AchievementCalculator.Calculate(small));
        var bigTime = Time(() => AchievementCalculator.Calculate(big));

        // 4x the days: linear is about 4x and a log factor, a cubic pass would be 64x.
        bigTime.Should().BeLessThan(TimeSpan.FromMilliseconds(Math.Max(smallTime.TotalMilliseconds * 14, 20)));
        bigTime.Should().BeLessThan(TimeSpan.FromSeconds(1));
    }

    private static AchievementEnrollment Year(int days)
    {
        var shape = Enumerable.Range(0, days).Select(i => new DayStatus(i, Day(i), 2, new HashSet<int>(), false)).ToList();
        List<DaySpan> weeks = [.. Enumerable.Range(0, days / 7).Select(w => new DaySpan(w * 7, w * 7 + 7))];
        List<DaySpan> phases = [.. Enumerable.Range(0, days / 28).Select(p => new DaySpan(p * 28, p * 28 + 28))];
        var crosses = Enumerable.Range(0, days).SelectMany(i => new[] { Live(i), new CompletedSession(i, 1, Guid.NewGuid(), Day(i)) }).ToList();
        return new(Guid.NewGuid(), shape, crosses, weeks, phases);
    }

    private static TimeSpan Time(Action work)
    {
        var best = TimeSpan.MaxValue;
        for (int i = 0; i < 5; i++)
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            work();
            var took = System.Diagnostics.Stopwatch.GetElapsedTime(started);
            best = took < best ? took : best;
        }

        return best;
    }

    [TestMethod]
    public void PerfectPhase_NeedsAMultiPhaseProgram()
    {
        var input = Input(Enroll(7, Enumerable.Range(0, 7).Select(i => Live(i))));

        Earned(input, AchievementId.PerfectPhase).Should().BeNull();
    }

    [TestMethod]
    public void Earned_AcrossPrograms_IsTheEarliestDate()
    {
        AchievementInput input = new(
            [
                Enroll(7, Enumerable.Range(0, 7).Select(i => Live(i, on: 20 + i))),
                Enroll(7, Enumerable.Range(0, 7).Select(i => Live(i))),
            ],
            []);

        Earned(input, AchievementId.FirstWeek).Should().Be(Day(6));
        Earned(input, AchievementId.FirstCross).Should().Be(Day(0));
    }

    [TestMethod]
    public void NewlyEarned_TheCrossThatMeetsTheThreshold_ReturnsOnlyThatBadge()
    {
        var before = Input(Enroll(14, Enumerable.Range(0, 9).Select(i => Live(i))));

        var earned = AchievementCalculator.NewlyEarned(before, before.WithCross(before.Enrollments[0].Id, 9, 0, Day(9)));

        earned.Select(a => a.Id).Should().Equal(AchievementId.Workouts10);
    }

    [TestMethod]
    public void NewlyEarned_FirstEverCross_EarnsTheFirstCross()
    {
        var before = Input(Enroll(14, []));

        var earned = AchievementCalculator.NewlyEarned(before, before.WithCross(before.Enrollments[0].Id, 0, 0, Day(0)));

        earned.Select(a => a.Id).Should().Equal(AchievementId.FirstCross);
    }

    [TestMethod]
    public void NewlyEarned_OnceTheCrossIsInTheHistory_FiresNoMore()
    {
        var before = Input(Enroll(14, []));
        var id = before.Enrollments[0].Id;
        var afterFirst = before.WithCross(id, 0, 0, Day(0));

        var second = AchievementCalculator.NewlyEarned(afterFirst, afterFirst.WithCross(id, 1, 0, Day(1)));

        second.Should().BeEmpty();
    }

    [TestMethod]
    public void NewlyEarned_AlreadyCrossedSession_EarnsNothing()
    {
        var before = Input(Enroll(14, [Live(0)]));

        var earned = AchievementCalculator.NewlyEarned(before, before.WithCross(before.Enrollments[0].Id, 0, 0, Day(5)));

        earned.Should().BeEmpty();
    }

    [TestMethod]
    public void NewlyEarned_WeekAndFirstProgramTogether_AreBothReturnedInGridOrder()
    {
        var before = Input(Enroll(7, Enumerable.Range(0, 6).Select(i => Live(i))));

        var earned = AchievementCalculator.NewlyEarned(before, before.WithCross(before.Enrollments[0].Id, 6, 0, Day(6)));

        earned.Select(a => a.Id).Should().Equal(AchievementId.FirstWeek, AchievementId.FirstProgram, AchievementId.Streak7);
    }
}
