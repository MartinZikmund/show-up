using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using ShowUp.Core.Storage;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.Tracking;
using SQLite;

namespace ShowUp.Core.Tests.Storage;

[TestClass]
public class SqliteTrackingRepositoryTests : StorageTestBase
{
    private static readonly DateOnly _today = new(2026, 12, 10);
    private const int DayCount = 30;

    private async Task<(SqliteTrackingRepository Repo, EnrollmentEntity Enrollment)> EnrolledAsync()
    {
        var repo = CreateRepository();
        var enrollment = await repo.EnrollAsync("p", 1, "t", new DateOnly(2026, 12, 1));
        return (repo, enrollment);
    }

    [TestMethod]
    public async Task Enroll_StrictWithAPastStart_StoresLenientUntilToday()
    {
        var repo = CreateRepository();

        var created = await repo.EnrollAsync("p", 1, "t", new DateOnly(2026, 12, 1), TrackingMode.Strict);

        var stored = (await repo.GetActiveEnrollmentsAsync()).Single(e => e.Id == created.Id);
        stored.Mode.Should().Be(TrackingMode.Strict);
        ModeTimeline.Of(stored).Should().Be(new ModeTimeline(TrackingMode.Strict, [new(TrackingMode.Lenient, _today)]));
    }

    [TestMethod]
    public async Task SetMode_StoresTheSwitchAndMarksTheRowForSync()
    {
        var (repo, e) = await EnrolledAsync();
        await (await Db.GetConnectionAsync()).ExecuteAsync("""UPDATE "EnrollmentEntity" SET "SyncPending" = 0""");

        await repo.SetModeAsync(e.Id, TrackingMode.Strict);

        var stored = (await repo.GetActiveEnrollmentsAsync()).Single();
        ModeTimeline.Of(stored).On(_today.AddDays(-1)).Should().Be(TrackingMode.Lenient);
        ModeTimeline.Of(stored).On(_today).Should().Be(TrackingMode.Strict);
        stored.SyncPending.Should().BeTrue();
    }

    [TestMethod]
    public async Task Enroll_WithStrikes_CountsFromToday()
    {
        var repo = CreateRepository();

        var created = await repo.EnrollAsync("p", 1, "t", new DateOnly(2026, 12, 1), strikes: true);

        (await repo.GetActiveEnrollmentsAsync()).Single(e => e.Id == created.Id).StrikesSince.Should().Be(_today);
    }

    [TestMethod]
    public async Task FailEnrollment_ActiveWithStrikes_EndsAsFailedAndMarksForSync()
    {
        var repo = CreateRepository();
        var e = await repo.EnrollAsync("p", 1, "t", _today, strikes: true);
        await (await Db.GetConnectionAsync()).ExecuteAsync("""UPDATE "EnrollmentEntity" SET "SyncPending" = 0""");

        (await repo.FailEnrollmentAsync(e.Id, [0, 1, 2])).Should().BeTrue();

        var stored = (await repo.GetAllEnrollmentsAsync()).Single();
        stored.EndReason.Should().Be(EnrollmentEndReason.Failed);
        stored.EndedAt.Should().NotBeNull();
        stored.SyncPending.Should().BeTrue();
    }

    [TestMethod]
    public async Task FailEnrollment_AlreadyEnded_LeavesItAsItWas()
    {
        var repo = CreateRepository();
        var e = await repo.EnrollAsync("p", 1, "t", _today, strikes: true);
        await repo.EndEnrollmentAsync(e.Id, EnrollmentEndReason.Abandoned);
        var before = (await repo.GetAllEnrollmentsAsync()).Single();
        Time.Advance(TimeSpan.FromHours(1));

        (await repo.FailEnrollmentAsync(e.Id, [0, 1, 2])).Should().BeFalse();

        var after = (await repo.GetAllEnrollmentsAsync()).Single();
        after.EndReason.Should().Be(EnrollmentEndReason.Abandoned);
        after.EndedAt.Should().Be(before.EndedAt);
        after.UpdatedAt.Should().Be(before.UpdatedAt);
    }

    [TestMethod]
    public async Task FailEnrollment_StrikesOff_ReturnsFalse()
    {
        var (repo, e) = await EnrolledAsync();

        (await repo.FailEnrollmentAsync(e.Id, [0, 1, 2])).Should().BeFalse();
        (await repo.GetActiveEnrollmentsAsync()).Should().ContainSingle();
    }

    [TestMethod]
    public async Task SetStrikes_OnAgain_KeepsTheFirstDay()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.SetStrikesAsync(e.Id, on: true);
        Time.Advance(TimeSpan.FromDays(2));

        await repo.SetStrikesAsync(e.Id, on: true);

        (await repo.GetActiveEnrollmentsAsync()).Single().StrikesSince.Should().Be(_today);
    }

    [TestMethod]
    public async Task SetStrikes_Off_ClearsIt()
    {
        var repo = CreateRepository();
        var e = await repo.EnrollAsync("p", 1, "t", _today, strikes: true);

        await repo.SetStrikesAsync(e.Id, on: false);

        (await repo.GetActiveEnrollmentsAsync()).Single().HasStrikes.Should().BeFalse();
    }

    [TestMethod]
    public async Task RestartEnrollment_UsesTheDerivedIdOnce()
    {
        var repo = CreateRepository();
        var failed = await repo.EnrollAsync("p", 1, "t", _today, TrackingMode.Strict, strikes: true);
        await repo.FailEnrollmentAsync(failed.Id, [0, 1, 2]);

        var first = await repo.RestartEnrollmentAsync(failed.Id, "p", 2, "t", _today, TrackingMode.Strict);
        var second = await repo.RestartEnrollmentAsync(failed.Id, "p", 2, "t", _today, TrackingMode.Strict);

        first.Id.Should().Be(EnrollmentIds.RestartOf(failed.Id));
        second.Id.Should().Be(first.Id);
        var active = (await repo.GetActiveEnrollmentsAsync()).Should().ContainSingle().Subject;
        active.Mode.Should().Be(TrackingMode.Strict);
        active.StrikesSince.Should().Be(_today);
        active.ProgramRevision.Should().Be(2);
    }

    [TestMethod]
    public async Task CrossSession_StoresTheDevicesUtcOffset()
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById("America/New_York", out var newYork))
        {
            Assert.Inconclusive("No America/New_York time zone on this machine.");
        }

        Time.SetLocalTimeZone(newYork);
        var (repo, e) = await EnrolledAsync();

        await repo.CrossSessionAsync(e.Id, 0, 0, new DateOnly(2026, 12, 1));

        (await repo.GetCompletionsAsync(e.Id)).Single().OffsetMinutes.Should().Be(-300);
    }

    [TestMethod]
    public async Task Enroll_StoresTheCulturesWeekStart()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("cs-CZ");
        try
        {
            var (repo, e) = await EnrolledAsync();

            (await repo.GetActiveEnrollmentsAsync()).Single().WeekStart.Should().Be(DayOfWeek.Monday);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public async Task SetStrikesPaused_PausesOnceKeepingCarriedThenResumesFromToday()
    {
        var repo = CreateRepository();
        var e = await repo.EnrollAsync("p", 1, "t", _today, strikes: true);

        await repo.SetStrikesPausedAsync(e.Id, true, [1]);
        Time.Advance(TimeSpan.FromDays(1));
        await repo.SetStrikesPausedAsync(e.Id, true, [1, 2]);
        var paused = (await repo.GetActiveEnrollmentsAsync()).Single();
        paused.StrikesPausedOn.Should().Be(_today, "a second pause keeps the first");
        paused.StrikesCarried.Should().Be("1");

        Time.Advance(TimeSpan.FromDays(4));
        await repo.SetStrikesPausedAsync(e.Id, false, []);

        var resumed = (await repo.GetActiveEnrollmentsAsync()).Single();
        resumed.StrikesPausedOn.Should().BeNull();
        resumed.StrikesSince.Should().Be(_today.AddDays(5));
        resumed.StrikesCarried.Should().Be("1");
    }

    [TestMethod]
    public async Task ReopenFailed_OnlyAStruckOutOne()
    {
        var repo = CreateRepository();
        var failed = await repo.EnrollAsync("p", 1, "t", _today, strikes: true);
        var stopped = await repo.EnrollAsync("q", 1, "t", _today, strikes: true);
        await repo.FailEnrollmentAsync(failed.Id, [0, 1, 2]);
        await repo.EndEnrollmentAsync(stopped.Id, EnrollmentEndReason.Abandoned);

        (await repo.ReopenFailedAsync(failed.Id, [])).Should().BeTrue();
        (await repo.ReopenFailedAsync(stopped.Id, [])).Should().BeFalse();

        (await repo.GetActiveEnrollmentsAsync()).Should().ContainSingle().Which.Id.Should().Be(failed.Id);
    }

    [TestMethod]
    public async Task KeepStruckOut_BreakCantBeStored_StaysStruckOutAndCanBeTriedAgain()
    {
        FakeCatalogService catalog = new(TestCatalog.Program("p", 1, [.. Enumerable.Repeat("run", 20)]));
        var service = TestEnrollments.Create(CreateRepository(), catalog, new WeakReferenceMessenger(), CreateSettings(), time: Time);
        var program = (await catalog.GetProgramAsync("p"))!;
        var id = (await service.EnrollAsync(program, program.Tracks[0], _today, TrackingMode.Strict, strikes: true)).Id;
        Time.Advance(TimeSpan.FromDays(3));
        (await service.StrikeOutAsync()).Should().Equal(id);
        var connection = await Db.GetConnectionAsync();
        await connection.ExecuteAsync(
            """CREATE TRIGGER "Full" BEFORE INSERT ON "SyncedSettingEntity" BEGIN SELECT RAISE(ABORT, 'disk full'); END""");

        var keep = () => service.KeepStruckOutAsync(id, _today, _today.AddDays(2));
        await keep.Should().ThrowAsync<SQLiteException>();
        (await service.GetAllAsync()).Should().BeEmpty("going on without the break would leave the missed days where they are");

        await connection.ExecuteAsync("""DROP TRIGGER "Full" """);
        await keep();
        (await service.GetAllAsync()).Should().ContainSingle().Which.Calendar.DateOf(0).Should().Be(_today.AddDays(3));
    }

    [TestMethod]
    public async Task SetModeAndSetStrikes_StampAMissingWeekStart()
    {
        var (repo, e) = await EnrolledAsync();
        var connection = await Db.GetConnectionAsync();
        await connection.ExecuteAsync("""UPDATE "EnrollmentEntity" SET "WeekStart" = NULL""");

        await repo.SetModeAsync(e.Id, TrackingMode.Strict);
        (await repo.GetActiveEnrollmentsAsync()).Single().WeekStart.Should().Be(System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);

        await connection.ExecuteAsync("""UPDATE "EnrollmentEntity" SET "WeekStart" = NULL""");
        await repo.SetStrikesAsync(e.Id, on: true);
        (await repo.GetActiveEnrollmentsAsync()).Single().WeekStart.Should().Be(System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
    }

    [TestMethod]
    public async Task SetStrikes_OffCarriesThenOnCountsFromThatDay()
    {
        var repo = CreateRepository();
        var e = await repo.EnrollAsync("p", 1, "t", _today, strikes: true);

        await repo.SetStrikesAsync(e.Id, on: false, [1]);
        var off = (await repo.GetActiveEnrollmentsAsync()).Single();
        off.HasStrikes.Should().BeFalse();
        off.StrikesCarried.Should().Be("1");

        Time.Advance(TimeSpan.FromDays(4));
        await repo.SetStrikesAsync(e.Id, on: true);

        var on = (await repo.GetActiveEnrollmentsAsync()).Single();
        on.StrikesSince.Should().Be(_today.AddDays(4));
        on.StrikesCarried.Should().Be("1", "strikes from before the pause stay");
    }

    [TestMethod]
    public async Task FailEnrollment_StoresTheStrikeDays_ReopenClearsThem()
    {
        var repo = CreateRepository();
        var e = await repo.EnrollAsync("p", 1, "t", _today, strikes: true);

        await repo.FailEnrollmentAsync(e.Id, [0, 2, 3]);
        (await repo.GetAllEnrollmentsAsync()).Single().StrikesAtEnd.Should().Be("0;2;3");

        await repo.ReopenFailedAsync(e.Id, [0, 3]);
        var reopened = (await repo.GetActiveEnrollmentsAsync()).Single();
        reopened.StrikesAtEnd.Should().BeNull();
        reopened.StrikesCarried.Should().Be("0;3");
    }

    [TestMethod]
    public async Task SetMode_EndedEnrollment_Throws()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.EndEnrollmentAsync(e.Id, EnrollmentEndReason.Abandoned);

        Func<Task> act = () => repo.SetModeAsync(e.Id, TrackingMode.Strict);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task CrossSession_FutureDay_Throws()
    {
        var (repo, e) = await EnrolledAsync();

        Func<Task> act = () => repo.CrossSessionAsync(e.Id, 0, 0, _today.AddDays(1));

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task CrossSession_PastDay_IsAllowed()
    {
        var (repo, e) = await EnrolledAsync();

        await repo.CrossSessionAsync(e.Id, 2, 0, _today.AddDays(-3));

        (await repo.GetCompletedSessionsAsync(e.Id)).Should().BeEquivalentTo([(2, 0)]);
        var connection = await Db.GetConnectionAsync();
        var row = await connection.Table<CompletionEntity>().FirstAsync();
        row.CompletedOnDayNumber.Should().Be(_today.DayNumber);
    }

    [TestMethod]
    public async Task CrossSession_EndedEnrollment_Throws()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.EndEnrollmentAsync(e.Id, EnrollmentEndReason.Abandoned);

        Func<Task> act = () => repo.CrossSessionAsync(e.Id, 0, 0, _today);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task CrossSession_OtherUsersEnrollment_Throws()
    {
        User.CurrentUserId = "a";
        var (repo, e) = await EnrolledAsync();
        User.CurrentUserId = "b";

        Func<Task> act = () => repo.CrossSessionAsync(e.Id, 0, 0, _today);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task CrossSession_NegativeIndex_Throws()
    {
        var (repo, e) = await EnrolledAsync();

        Func<Task> negativeDay = () => repo.CrossSessionAsync(e.Id, -1, 0, _today);
        Func<Task> negativeSession = () => repo.CrossSessionAsync(e.Id, 0, -1, _today);

        await negativeDay.Should().ThrowAsync<ArgumentOutOfRangeException>();
        await negativeSession.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public async Task UncrossSession_EndedEnrollment_Throws()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.EndEnrollmentAsync(e.Id, EnrollmentEndReason.Finished);

        Func<Task> act = () => repo.UncrossSessionAsync(e.Id, 0, 0);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task Recross_AfterUncross_AddsNewRowAndKeepsTombstone()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.CrossSessionAsync(e.Id, 0, 0, _today);
        await repo.UncrossSessionAsync(e.Id, 0, 0);

        await repo.CrossSessionAsync(e.Id, 0, 0, _today);

        var connection = await Db.GetConnectionAsync();
        var rows = await connection.Table<CompletionEntity>().ToListAsync();
        rows.Should().HaveCount(2);
        rows.Count(r => r.DeletedAt != null).Should().Be(1);
        (await repo.GetCompletedSessionsAsync(e.Id)).Should().BeEquivalentTo([(0, 0)]);
    }

    [TestMethod]
    public async Task CrossSession_Twice_StoresOneRow()
    {
        var (repo, e) = await EnrolledAsync();

        await repo.CrossSessionAsync(e.Id, 0, 0, _today);
        await repo.CrossSessionAsync(e.Id, 0, 0, _today);

        var connection = await Db.GetConnectionAsync();
        (await connection.Table<CompletionEntity>().CountAsync()).Should().Be(1);
    }

    [TestMethod]
    public async Task GetCompleted_DuplicateRowsFromTwoDevices_CountsOnce()
    {
        var (repo, e) = await EnrolledAsync();
        await InsertCompletionAsync(e.Id, "dev-a");
        await InsertCompletionAsync(e.Id, "dev-b");

        var completed = await repo.GetCompletedSessionsAsync(e.Id);

        completed.Should().HaveCount(1);
    }

    [TestMethod]
    public async Task Uncross_DuplicateRows_TombstonesAll()
    {
        var (repo, e) = await EnrolledAsync();
        await InsertCompletionAsync(e.Id, "dev-a");
        await InsertCompletionAsync(e.Id, "dev-b");

        await repo.UncrossSessionAsync(e.Id, 1, 0);

        (await repo.GetCompletedSessionsAsync(e.Id)).Should().BeEmpty();
        var connection = await Db.GetConnectionAsync();
        var rows = await connection.Table<CompletionEntity>().ToListAsync();
        rows.Should().HaveCount(2).And.OnlyContain(r => r.DeletedAt != null);
    }

    [TestMethod]
    public async Task Reads_OtherUsersRows_AreInvisible()
    {
        User.CurrentUserId = "a";
        var repo = CreateRepository();
        var enrollment = await repo.EnrollAsync("p", 1, "t", _today);
        await repo.LogBonusAsync(null, "Run", _today, 20);

        User.CurrentUserId = "b";
        (await repo.GetActiveEnrollmentsAsync()).Should().BeEmpty();
        (await repo.GetBonusWorkoutsAsync(_today, _today)).Should().BeEmpty();
        (await repo.GetCompletedSessionsAsync(enrollment.Id)).Should().BeEmpty();

        User.CurrentUserId = "a";
        (await repo.GetActiveEnrollmentsAsync()).Should().ContainSingle();
        enrollment.UserId.Should().Be("a");
    }

    [TestMethod]
    public async Task Reads_AnonymousScope_SeesOnlyAnonymousRows()
    {
        User.CurrentUserId = null;
        var repo = CreateRepository();
        await repo.EnrollAsync("p", 1, "t", _today);
        await repo.LogBonusAsync(null, "Run", _today, null);

        (await repo.GetActiveEnrollmentsAsync()).Should().ContainSingle();
        (await repo.GetBonusWorkoutsAsync(_today, _today)).Should().ContainSingle();

        User.CurrentUserId = "a";
        (await repo.GetActiveEnrollmentsAsync()).Should().BeEmpty();
        (await repo.GetBonusWorkoutsAsync(_today, _today)).Should().BeEmpty();
    }

    [TestMethod]
    public async Task EndEnrollment_RemovesFromActive()
    {
        var (repo, e) = await EnrolledAsync();

        await repo.EndEnrollmentAsync(e.Id, EnrollmentEndReason.Finished);

        (await repo.GetActiveEnrollmentsAsync()).Should().BeEmpty();
    }

    [TestMethod]
    public async Task GetAllEnrollments_IncludesEndedOnes()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.EndEnrollmentAsync(e.Id, EnrollmentEndReason.Abandoned);

        var all = await repo.GetAllEnrollmentsAsync();

        all.Should().ContainSingle().Which.EndReason.Should().Be(EnrollmentEndReason.Abandoned);
    }

    [TestMethod]
    public async Task LogBonus_FutureDate_Throws()
    {
        var repo = CreateRepository();

        Func<Task> act = () => repo.LogBonusAsync(null, "Run", _today.AddDays(1), null);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public async Task LogBonus_BlankTitle_Throws(string title)
    {
        var repo = CreateRepository();

        Func<Task> act = () => repo.LogBonusAsync(null, title, _today, null);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [TestMethod]
    public async Task Bonus_LogAndRangeQuery_RoundTrips()
    {
        var repo = CreateRepository();
        await repo.LogBonusAsync("w1", "Pushups", _today, 15);
        var outside = await repo.LogBonusAsync(null, "Old", _today.AddDays(-10), null);

        var inRange = await repo.GetBonusWorkoutsAsync(_today.AddDays(-1), _today.AddDays(1));

        inRange.Should().ContainSingle();
        inRange[0].Title.Should().Be("Pushups");
        inRange[0].WorkoutId.Should().Be("w1");
        inRange[0].Date.Should().Be(_today);
        inRange[0].DurationMinutes.Should().Be(15);

        await repo.RemoveBonusAsync(outside.Id);
        (await repo.GetBonusWorkoutsAsync(_today.AddDays(-20), _today)).Should().ContainSingle();
    }

    [TestMethod]
    public async Task Shifts_ShiftAndRead_RoundTrips()
    {
        var (repo, e) = await EnrolledAsync();

        await repo.ShiftScheduleAsync(e.Id, new DateOnly(2026, 12, 5), 2, DayCount);

        var shifts = await repo.GetShiftsAsync(e.Id);
        shifts.Should().BeEquivalentTo([new ScheduleShift(new DateOnly(2026, 12, 5), 2)]);
    }

    [TestMethod]
    public async Task RemoveLatestShift_TwoShifts_RemovesTheNewestAndSyncsIt()
    {
        var (repo, e) = await EnrolledAsync();
        ScheduleShift first = new(_today, 2);
        ScheduleShift second = new(_today.AddDays(2), 3);
        await repo.ShiftScheduleAsync(e.Id, first.FromDate, first.Days, DayCount);
        Time.Advance(TimeSpan.FromMinutes(1));
        await repo.ShiftScheduleAsync(e.Id, second.FromDate, second.Days, DayCount);

        await repo.RemoveLatestShiftAsync(e.Id, second);

        (await repo.GetShiftsAsync(e.Id)).Should().Equal(first);
        var row = (await (await Db.GetConnectionAsync()).Table<ScheduleShiftEntity>().ToListAsync()).Single(s => s.Days == 3);
        row.DeletedAt.Should().NotBeNull();
        row.SyncPending.Should().BeTrue();
    }

    [TestMethod]
    public async Task RemoveLatestShift_NoLongerTheLatest_Throws()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.ShiftScheduleAsync(e.Id, _today, 2, DayCount);

        Func<Task> act = () => repo.RemoveLatestShiftAsync(e.Id, new ScheduleShift(_today, 3));

        await act.Should().ThrowAsync<InvalidOperationException>();
        (await repo.GetShiftsAsync(e.Id)).Should().ContainSingle();
    }

    [TestMethod]
    public async Task Shift_ZeroDays_Throws()
    {
        var (repo, e) = await EnrolledAsync();

        Func<Task> act = () => repo.ShiftScheduleAsync(e.Id, _today, 0, DayCount);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public async Task Shift_ThirtyOneDays_Throws()
    {
        var (repo, e) = await EnrolledAsync();

        Func<Task> act = () => repo.ShiftScheduleAsync(e.Id, _today, 31, DayCount);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public async Task Shift_FromTodayWithTodayCrossed_StartsTomorrow()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.CrossSessionAsync(e.Id, 9, 0, _today);

        await repo.ShiftScheduleAsync(e.Id, _today, 2, DayCount);

        var shifts = await repo.GetShiftsAsync(e.Id);
        shifts.Should().BeEquivalentTo([new ScheduleShift(_today.AddDays(1), 2)]);
        EnrollmentCalendar calendar = new(e.StartDate, DayCount, shifts);
        calendar.DateOf(9).Should().Be(_today);
        calendar.DateOf(10).Should().Be(_today.AddDays(3));
    }

    [TestMethod]
    public async Task Shift_EndedEnrollment_Throws()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.EndEnrollmentAsync(e.Id, EnrollmentEndReason.Abandoned);

        Func<Task> act = () => repo.ShiftScheduleAsync(e.Id, _today, 1, DayCount);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task Shift_OtherUsersEnrollment_Throws()
    {
        User.CurrentUserId = "a";
        var (repo, e) = await EnrolledAsync();
        User.CurrentUserId = "b";

        Func<Task> act = () => repo.ShiftScheduleAsync(e.Id, _today, 1, DayCount);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task Shift_ClampedPastCalendarEnd_Throws()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.CrossSessionAsync(e.Id, 9, 0, _today);

        Func<Task> act = () => repo.ShiftScheduleAsync(e.Id, _today, 1, 10);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task GetShifts_SameCreatedAt_OrdersById()
    {
        var (repo, e) = await EnrolledAsync();
        var connection = await Db.GetConnectionAsync();
        Guid low = Guid.Parse("00000000-0000-0000-0000-000000000001");
        Guid high = Guid.Parse("ffffffff-0000-0000-0000-000000000000");
        foreach ((Guid id, int days) in new[] { (high, 5), (low, 3) })
        {
            await connection.InsertAsync(new ScheduleShiftEntity
            {
                Id = id,
                EnrollmentId = e.Id,
                FromDate = new DateOnly(2026, 12, 20),
                Days = days,
                CreatedAt = Time.GetUtcNow(),
                UpdatedAt = Time.GetUtcNow(),
                DeviceId = "d",
            });
        }

        var shifts = await repo.GetShiftsAsync(e.Id);

        shifts.Select(s => s.Days).Should().Equal(3, 5);
    }

    [TestMethod]
    public async Task GetCompletions_DuplicateRows_KeepsEarliestDeterministically()
    {
        var (repo, e) = await EnrolledAsync();
        Guid low = Guid.Parse("00000000-0000-0000-0000-000000000001");
        Guid high = Guid.Parse("ffffffff-0000-0000-0000-000000000000");
        Guid later = Guid.Parse("00000000-0000-0000-0000-000000000000");
        await InsertCompletionAsync(e.Id, "a", high, Time.GetUtcNow());
        await InsertCompletionAsync(e.Id, "b", low, Time.GetUtcNow());
        await InsertCompletionAsync(e.Id, "c", later, Time.GetUtcNow().AddMinutes(5));

        var completions = await repo.GetCompletionsAsync(e.Id);

        completions.Should().ContainSingle().Which.CompletionId.Should().Be(low);
    }

    [TestMethod]
    public async Task GetCompletions_ReturnsCompletedOnDate()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.CrossSessionAsync(e.Id, 3, 1, _today.AddDays(-2));

        var completions = await repo.GetCompletionsAsync(e.Id);

        completions.Should().ContainSingle();
        completions[0].DayIndex.Should().Be(3);
        completions[0].SessionIndex.Should().Be(1);
        completions[0].CompletedOn.Should().Be(_today);
    }

    [TestMethod]
    public async Task CrossSession_GivenCompletionId_UsesIt()
    {
        var (repo, e) = await EnrolledAsync();
        var id = Guid.NewGuid();

        await repo.CrossSessionAsync(e.Id, 2, 0, _today, completionId: id);

        (await repo.GetCompletionsAsync(e.Id)).Should().ContainSingle().Which.CompletionId.Should().Be(id);
    }

    [TestMethod]
    public async Task CrossSession_AlreadyCrossedWithNewId_KeepsOriginal()
    {
        var (repo, e) = await EnrolledAsync();
        var first = Guid.NewGuid();
        await repo.CrossSessionAsync(e.Id, 2, 0, _today, completionId: first);

        await repo.CrossSessionAsync(e.Id, 2, 0, _today, completionId: Guid.NewGuid());

        (await repo.GetCompletionsAsync(e.Id)).Should().ContainSingle().Which.CompletionId.Should().Be(first);
    }

    [TestMethod]
    public async Task GetCompletions_ReturnsCompletedAt()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.CrossSessionAsync(e.Id, 2, 0, _today);

        (await repo.GetCompletionsAsync(e.Id)).Should().ContainSingle().Which.CompletedAt.Should().Be(Time.GetUtcNow());
    }

    [TestMethod]
    public async Task CrossSession_WithInk_RoundTripsInCompletions()
    {
        var (repo, e) = await EnrolledAsync();
        const string ink = "[[0.1,0.1,0.9,0.9],[0.9,0.1,0.1,0.9]]";
        await repo.CrossSessionAsync(e.Id, 2, 0, _today, ink);
        await repo.CrossSessionAsync(e.Id, 2, 1, _today);

        var completions = await repo.GetCompletionsAsync(e.Id);

        completions.Select(c => c.InkJson).Should().Equal(ink, null);
    }

    [TestMethod]
    public async Task Writes_SetUpdatedAtAndDeviceId()
    {
        Device.DeviceId = "dev-x";
        var (repo, e) = await EnrolledAsync();
        e.DeviceId.Should().Be("dev-x");
        e.CreatedAt.Should().Be(Time.GetUtcNow());

        Time.Advance(TimeSpan.FromHours(1));
        await repo.EndEnrollmentAsync(e.Id, EnrollmentEndReason.Abandoned);

        var connection = await Db.GetConnectionAsync();
        var row = await connection.Table<EnrollmentEntity>().FirstAsync();
        row.UpdatedAt.Should().Be(Time.GetUtcNow());
        row.UpdatedAt.Should().BeAfter(row.CreatedAt);
        row.DeviceId.Should().Be("dev-x");
        row.EndReason.Should().Be(EnrollmentEndReason.Abandoned);
        row.EndedAt.Should().Be(Time.GetUtcNow());
    }

    [TestMethod]
    public async Task Uncross_SetsUpdatedAtAndDeviceId()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.CrossSessionAsync(e.Id, 1, 0, _today);
        Device.DeviceId = "dev-y";
        Time.Advance(TimeSpan.FromHours(1));

        await repo.UncrossSessionAsync(e.Id, 1, 0);

        var connection = await Db.GetConnectionAsync();
        var row = (await connection.Table<CompletionEntity>().ToListAsync()).Should().ContainSingle().Subject;
        row.DeletedAt.Should().Be(Time.GetUtcNow());
        row.UpdatedAt.Should().Be(Time.GetUtcNow());
        row.DeviceId.Should().Be("dev-y");
    }

    [TestMethod]
    public async Task RemoveEnded_DeletesTheProgramWithEverythingInItAndSyncsThat()
    {
        var (repo, e) = await EnrolledAsync();
        var notes = CreateNotesRepository();
        var metrics = CreateMetricsRepository();
        await repo.CrossSessionAsync(e.Id, 0, 0, e.StartDate);
        await repo.ShiftScheduleAsync(e.Id, _today, 2, DayCount);
        await notes.SetNotesAsync(e.Id, [new NoteEdit(0, null, "Hard")]);
        await metrics.SetValuesAsync(MetricTarget.ForSession(e.Id, 0, 0, "fit"), new Dictionary<string, MetricValue> { ["reps"] = new MetricValue(20) });
        await repo.EndEnrollmentAsync(e.Id, EnrollmentEndReason.Abandoned);
        var other = await repo.EnrollAsync("q", 1, "t", _today);
        await repo.CrossSessionAsync(other.Id, 0, 0, _today);
        Time.Advance(TimeSpan.FromHours(1));

        await repo.RemoveEndedEnrollmentAsync(e.Id);

        (await repo.GetAllEnrollmentsAsync()).Select(x => x.Id).Should().Equal(other.Id);
        (await repo.GetCompletionsAsync(other.Id)).Should().ContainSingle();
        var connection = await Db.GetConnectionAsync();
        List<SyncableEntity> removed =
        [
            .. (await connection.Table<EnrollmentEntity>().ToListAsync()).Where(x => x.Id == e.Id),
            .. (await connection.Table<CompletionEntity>().ToListAsync()).Where(x => x.EnrollmentId == e.Id),
            .. (await connection.Table<ScheduleShiftEntity>().ToListAsync()).Where(x => x.EnrollmentId == e.Id),
            .. (await connection.Table<NoteEntity>().ToListAsync()).Where(x => x.EnrollmentId == e.Id),
            .. (await connection.Table<MetricEntryEntity>().ToListAsync()).Where(x => x.EnrollmentId == e.Id),
        ];
        removed.Should().HaveCount(5).And.OnlyContain(x => x.DeletedAt == Time.GetUtcNow() && x.SyncPending);
    }

    [TestMethod]
    public async Task RemoveEnded_ARunningProgram_ThrowsAndKeepsIt()
    {
        var (repo, e) = await EnrolledAsync();

        var act = () => repo.RemoveEndedEnrollmentAsync(e.Id);

        await act.Should().ThrowAsync<InvalidOperationException>();
        (await repo.GetActiveEnrollmentsAsync()).Should().ContainSingle();
    }

    [TestMethod]
    public async Task RemoveBonus_SetsUpdatedAtAndDeviceId()
    {
        var repo = CreateRepository();
        var bonus = await repo.LogBonusAsync(null, "Run", _today, null);
        Device.DeviceId = "dev-y";
        Time.Advance(TimeSpan.FromHours(1));

        await repo.RemoveBonusAsync(bonus.Id);

        var connection = await Db.GetConnectionAsync();
        var row = (await connection.Table<BonusWorkoutEntity>().ToListAsync()).Should().ContainSingle().Subject;
        row.DeletedAt.Should().Be(Time.GetUtcNow());
        row.UpdatedAt.Should().Be(Time.GetUtcNow());
        row.DeviceId.Should().Be("dev-y");
    }

    [TestMethod]
    public async Task EndEnrollment_StampsTheEndingDevice()
    {
        var (repo, e) = await EnrolledAsync();
        Device.DeviceId = "dev-y";

        await repo.EndEnrollmentAsync(e.Id, EnrollmentEndReason.Finished);

        var connection = await Db.GetConnectionAsync();
        (await connection.Table<EnrollmentEntity>().FirstAsync()).DeviceId.Should().Be("dev-y");
    }

    [TestMethod]
    public async Task ReplaceEnrollment_EndsTheOldAndStartsTheNew()
    {
        var (repo, old) = await EnrolledAsync();
        Time.Advance(TimeSpan.FromHours(1));

        var created = await repo.ReplaceEnrollmentAsync(old.Id, EnrollmentEndReason.Abandoned, "q", 2, "t2", _today);

        var active = await repo.GetActiveEnrollmentsAsync();
        active.Should().ContainSingle().Which.Id.Should().Be(created.Id);
        var connection = await Db.GetConnectionAsync();
        var ended = await connection.FindAsync<EnrollmentEntity>(old.Id);
        ended.EndReason.Should().Be(EnrollmentEndReason.Abandoned);
        ended.UpdatedAt.Should().Be(Time.GetUtcNow());
    }

    [TestMethod]
    public async Task ReplaceEnrollment_InsertFails_OldStaysActive()
    {
        var (repo, old) = await EnrolledAsync();
        var connection = await Db.GetConnectionAsync();
        await connection.ExecuteAsync("""
            CREATE TRIGGER "NoNewEnrollments" BEFORE INSERT ON "EnrollmentEntity"
            BEGIN SELECT RAISE(ABORT, 'insert refused'); END
            """);

        Func<Task> act = () => repo.ReplaceEnrollmentAsync(old.Id, EnrollmentEndReason.Abandoned, "q", 2, "t2", _today);

        await act.Should().ThrowAsync<Exception>();
        var active = await repo.GetActiveEnrollmentsAsync();
        active.Should().ContainSingle().Which.Id.Should().Be(old.Id);
    }

    [TestMethod]
    public async Task Backfill_Sessions_StoresBackfilledCrossesOnTheirDates()
    {
        var (repo, e) = await EnrolledAsync();

        await repo.BackfillAsync(e.Id, [new(0, 0, new DateOnly(2026, 12, 1)), new(1, 1, new DateOnly(2026, 12, 2))]);

        var completions = await repo.GetCompletionsAsync(e.Id);
        completions.Select(c => (c.DayIndex, c.SessionIndex, c.CompletedOn, c.Backfilled, c.InkJson))
            .Should().Equal((0, 0, new DateOnly(2026, 12, 1), true, (string?)null), (1, 1, new DateOnly(2026, 12, 2), true, (string?)null));
    }

    [TestMethod]
    public async Task Backfill_AlreadyCrossed_KeepsTheLiveCross()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.CrossSessionAsync(e.Id, 0, 0, new DateOnly(2026, 12, 1));

        await repo.BackfillAsync(e.Id, [new(0, 0, new DateOnly(2026, 12, 1)), new(1, 0, new DateOnly(2026, 12, 2))]);

        var completions = await repo.GetCompletionsAsync(e.Id);
        completions.Should().HaveCount(2);
        completions[0].Backfilled.Should().BeFalse();
        completions[1].Backfilled.Should().BeTrue();
    }

    [TestMethod]
    public async Task Backfill_OneFutureDay_WritesNothing()
    {
        var (repo, e) = await EnrolledAsync();

        Func<Task> act = () => repo.BackfillAsync(e.Id, [new(0, 0, _today), new(1, 0, _today.AddDays(1))]);

        await act.Should().ThrowAsync<InvalidOperationException>();
        (await repo.GetCompletionsAsync(e.Id)).Should().BeEmpty();
    }

    [TestMethod]
    public async Task Backfill_EndedEnrollment_Throws()
    {
        var (repo, e) = await EnrolledAsync();
        await repo.EndEnrollmentAsync(e.Id, EnrollmentEndReason.Abandoned);

        Func<Task> act = () => repo.BackfillAsync(e.Id, [new(0, 0, new DateOnly(2026, 12, 1))]);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task AddFinished_StoresAnEndedEnrollmentWithBackfilledCrosses()
    {
        var repo = CreateRepository();

        var enrollment = await repo.AddFinishedEnrollmentAsync(
            "p", 1, "t", new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 2), [new(0, 0, new DateOnly(2025, 1, 1)), new(1, 0, new DateOnly(2025, 1, 2))]);

        enrollment.EndReason.Should().Be(EnrollmentEndReason.Finished);
        DateOnly.FromDateTime(enrollment.EndedAt!.Value.UtcDateTime).Should().Be(new DateOnly(2025, 1, 2));
        (await repo.GetActiveEnrollmentsAsync()).Should().BeEmpty();
        (await repo.GetAllEnrollmentsAsync()).Should().ContainSingle().Which.Id.Should().Be(enrollment.Id);
        (await repo.GetCompletionsAsync(enrollment.Id)).Should().HaveCount(2).And.OnlyContain(c => c.Backfilled);
    }

    [TestMethod]
    public async Task AddFinished_EndInTheFuture_WritesNothing()
    {
        var repo = CreateRepository();

        Func<Task> act = () => repo.AddFinishedEnrollmentAsync("p", 1, "t", _today, _today.AddDays(1), [new(0, 0, _today)]);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
        (await repo.GetAllEnrollmentsAsync()).Should().BeEmpty();
    }

    [TestMethod]
    public async Task AddFinished_EndBeforeStart_Throws()
    {
        var repo = CreateRepository();

        Func<Task> act = () => repo.AddFinishedEnrollmentAsync("p", 1, "t", _today, _today.AddDays(-1), []);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public async Task AddFinished_SessionOutsideTheDates_WritesNothing()
    {
        var repo = CreateRepository();

        Func<Task> act = () => repo.AddFinishedEnrollmentAsync(
            "p", 1, "t", new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 2), [new(0, 0, new DateOnly(2025, 1, 1)), new(5, 0, new DateOnly(2025, 1, 6))]);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
        (await repo.GetAllEnrollmentsAsync()).Should().BeEmpty();
    }

    [TestMethod]
    public async Task Backfill_WriteFailsMidway_WritesNothing()
    {
        var (repo, e) = await EnrolledAsync();
        await RefuseCompletionOnDayAsync(1);

        Func<Task> act = () => repo.BackfillAsync(e.Id, [new(0, 0, new DateOnly(2026, 12, 1)), new(1, 0, new DateOnly(2026, 12, 2))]);

        await act.Should().ThrowAsync<Exception>();
        (await repo.GetCompletionsAsync(e.Id)).Should().BeEmpty();
    }

    [TestMethod]
    public async Task AddFinished_WriteFailsMidway_WritesNothing()
    {
        var repo = CreateRepository();
        await RefuseCompletionOnDayAsync(1);

        Func<Task> act = () => repo.AddFinishedEnrollmentAsync(
            "p", 1, "t", new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 2), [new(0, 0, new DateOnly(2025, 1, 1)), new(1, 0, new DateOnly(2025, 1, 2))]);

        await act.Should().ThrowAsync<Exception>();
        (await repo.GetAllEnrollmentsAsync()).Should().BeEmpty();
        var connection = await Db.GetConnectionAsync();
        (await connection.Table<CompletionEntity>().CountAsync()).Should().Be(0);
    }

    [TestMethod]
    public async Task AddFinished_SameProgramTrackAndDates_IsRefused()
    {
        var repo = CreateRepository();
        await repo.AddFinishedEnrollmentAsync("p", 1, "t", new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 2), [new(0, 0, new DateOnly(2025, 1, 1))]);

        Func<Task> again = () => repo.AddFinishedEnrollmentAsync("p", 2, "t", new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 2), [new(0, 0, new DateOnly(2025, 1, 1))]);

        await again.Should().ThrowAsync<DuplicateFinishedProgramException>();
        (await repo.GetAllEnrollmentsAsync()).Should().ContainSingle();
    }

    [TestMethod]
    public async Task AddFinished_OtherDates_IsAllowed()
    {
        var repo = CreateRepository();
        await repo.AddFinishedEnrollmentAsync("p", 1, "t", new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 2), []);

        await repo.AddFinishedEnrollmentAsync("p", 1, "t", new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 3), []);

        (await repo.GetAllEnrollmentsAsync()).Should().HaveCount(2);
    }

    private async Task RefuseCompletionOnDayAsync(int dayIndex)
    {
        var connection = await Db.GetConnectionAsync();
        await connection.ExecuteAsync($"""
            CREATE TRIGGER "RefuseDay" BEFORE INSERT ON "CompletionEntity" WHEN NEW."DayIndex" = {dayIndex}
            BEGIN SELECT RAISE(ABORT, 'insert refused'); END
            """);
    }

    private Task InsertCompletionAsync(Guid enrollmentId, string deviceId) =>
        InsertCompletionAsync(enrollmentId, deviceId, Guid.NewGuid(), Time.GetUtcNow());

    private async Task InsertCompletionAsync(Guid enrollmentId, string deviceId, Guid id, DateTimeOffset completedAt)
    {
        var connection = await Db.GetConnectionAsync();
        await connection.InsertAsync(new CompletionEntity
        {
            Id = id,
            EnrollmentId = enrollmentId,
            DayIndex = 1,
            SessionIndex = 0,
            CompletedOnDayNumber = _today.DayNumber,
            CompletedAt = completedAt,
            CreatedAt = Time.GetUtcNow(),
            UpdatedAt = Time.GetUtcNow(),
            DeviceId = deviceId,
        });
    }
}
