using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using ShowUp.Core.Storage;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Sync;

/// <summary>Three strikes across devices: a stale device never strikes out, and on-time crosses that arrive late reopen it.</summary>
[TestClass]
public sealed class StrikeSyncTests
{
    private static readonly DateOnly _today = DateOnly.FromDateTime(SyncWorld.Start.UtcDateTime);

    private readonly FakeCatalogService _catalog = new(
        TestCatalog.Program("s", 1, "run", "run", "run", "run", "run", "run", "run", "run"),
        TestCatalog.Program("q", 1, "abs", "abs", "abs", "abs", "abs", "abs", "abs", "abs"));
    private SyncWorld _world = null!;

    [TestInitialize]
    public void Init() => _world = new();

    [TestCleanup]
    public async Task Cleanup() => await _world.DisposeAsync();

    [TestMethod]
    public async Task StaleLaptop_NeverStrikesOutAProgramCrossedOnTimeOnThePhone()
    {
        var phone = Device("phone");
        var laptop = Device("laptop");
        var active = await StartAsync(phone);
        await SyncAsync(phone);
        await SyncAsync(laptop);

        // The phone crosses every day on the day, and syncs each time; the laptop sits in a drawer.
        for (int day = 0; day < 4; day++)
        {
            await phone.Service.CrossAsync(active.Id, day, 0);
            await SyncAsync(phone);
            _world.Advance(TimeSpan.FromDays(1));
        }

        _world.Advance(TimeSpan.FromHours(1));
        (await phone.Service.StrikeOutAsync()).Should().BeEmpty("the phone has every cross");

        // The laptop is opened: its refresh runs before its first pull.
        (await laptop.Service.StrikeOutAsync()).Should().BeEmpty("no sync since the third strike's cut-off: its data proves nothing");
        await SyncAsync(laptop);
        (await laptop.Service.StrikeOutAsync()).Should().BeEmpty("the pull brought every cross");
        await SyncAsync(phone);

        (await phone.Sim.Tracking.GetAllEnrollmentsAsync()).Single().EndedAt.Should().BeNull();
        (await laptop.Sim.Tracking.GetAllEnrollmentsAsync()).Single().EndedAt.Should().BeNull();
        (await phone.Sim.Tracking.GetCompletionsAsync(active.Id)).Should().HaveCount(4);
    }

    [TestMethod]
    public async Task OnTimeCrossesArrivingLate_ReopenTheProgramEverywhere()
    {
        var phone = Device("phone");
        var laptop = Device("laptop");
        var active = await StartAsync(phone);
        await SyncAsync(phone);
        await SyncAsync(laptop);

        // The phone crosses days 0-2 on time but stays offline.
        for (int day = 0; day < 3; day++)
        {
            await phone.Service.CrossAsync(active.Id, day, 0);
            _world.Advance(TimeSpan.FromDays(1));
        }

        _world.Advance(TimeSpan.FromHours(1));
        await SyncAsync(laptop);
        (await laptop.Service.StrikeOutAsync()).Should().Equal([active.Id], "by everything the server had, three days were missed");
        await SyncAsync(laptop);

        // The next day after noon, once every day up to the end has closed on the phone too.
        _world.Advance(TimeSpan.FromDays(1));
        await SyncAsync(phone);
        (await phone.Sim.Tracking.GetAllEnrollmentsAsync()).Single().EndReason.Should().Be(EnrollmentEndReason.Failed, "the laptop's end arrived");
        await phone.Service.StrikeOutAsync();
        await SyncAsync(phone);
        await SyncAsync(laptop);

        (await phone.Sim.Tracking.GetActiveEnrollmentsAsync()).Should().ContainSingle("the crosses were on time");
        (await laptop.Sim.Tracking.GetActiveEnrollmentsAsync()).Should().ContainSingle();
        (await laptop.Service.StrikeOutAsync()).Should().BeEmpty();
    }

    [TestMethod]
    public async Task StartedAgain_IsNeverReopened()
    {
        var phone = Device("phone");
        var laptop = Device("laptop");
        var active = await StartAsync(phone);
        await SyncAsync(phone);
        await SyncAsync(laptop);
        for (int day = 0; day < 3; day++)
        {
            await phone.Service.CrossAsync(active.Id, day, 0);
            _world.Advance(TimeSpan.FromDays(1));
        }

        _world.Advance(TimeSpan.FromHours(1));
        await SyncAsync(laptop);
        await laptop.Service.StrikeOutAsync();
        await laptop.Service.StartAgainAsync(active.Id);
        await SyncAsync(laptop);

        await SyncAsync(phone);
        await phone.Service.StrikeOutAsync();

        var rows = await phone.Sim.Tracking.GetAllEnrollmentsAsync();
        rows.Single(e => e.Id == active.Id).EndReason.Should().Be(EnrollmentEndReason.Failed, "the user already started it again");
        rows.Should().ContainSingle(e => e.EndedAt == null).Which.Id.Should().Be(EnrollmentIds.RestartOf(active.Id));
    }

    [TestMethod]
    public async Task StrikesPause_AgreesOnBothDevices()
    {
        var phone = Device("phone");
        var laptop = Device("laptop");
        var active = await StartAsync(phone);
        await SyncAsync(phone);
        await SyncAsync(laptop);

        // Pro lapses: both devices see the program read-only on the same day, with the same strike counted before it.
        await phone.Sim.Tracking.SetStrikesPausedAsync(active.Id, true, [1]);
        await laptop.Sim.Tracking.SetStrikesPausedAsync(active.Id, true, [1]);
        await SyncAsync(phone);
        await SyncAsync(laptop);
        await SyncAsync(phone);

        var onPhone = (await phone.Sim.Tracking.GetActiveEnrollmentsAsync()).Single();
        var onLaptop = (await laptop.Sim.Tracking.GetActiveEnrollmentsAsync()).Single();
        onPhone.StrikesPausedOn.Should().Be(_today).And.Be(onLaptop.StrikesPausedOn);
        onPhone.StrikesCarried.Should().Be("1").And.Be(onLaptop.StrikesCarried);

        // Renewed a week later on the phone: the laptop picks up the new start of the count.
        _world.Advance(TimeSpan.FromDays(7));
        await phone.Sim.Tracking.SetStrikesPausedAsync(active.Id, false, []);
        await SyncAsync(phone);
        await SyncAsync(laptop);

        onLaptop = (await laptop.Sim.Tracking.GetActiveEnrollmentsAsync()).Single();
        onLaptop.StrikesPausedOn.Should().BeNull();
        onLaptop.StrikesSince.Should().Be(_today.AddDays(7));
        onLaptop.StrikesCarried.Should().Be("1");
    }

    [TestMethod]
    public async Task Reopened_DaysWhileWronglyEndedNeverStrikeItOutAgain()
    {
        var phone = Device("phone");
        var laptop = Device("laptop");
        var active = await StartAsync(phone);
        await SyncAsync(phone);
        await SyncAsync(laptop);

        // The phone crosses days 0-2 on time, offline; the laptop strikes it out on what the server had.
        for (int day = 0; day < 3; day++)
        {
            await phone.Service.CrossAsync(active.Id, day, 0);
            _world.Advance(TimeSpan.FromDays(1));
        }

        _world.Advance(TimeSpan.FromHours(1));
        await SyncAsync(laptop);
        (await laptop.Service.StrikeOutAsync()).Should().Equal([active.Id]);
        await SyncAsync(laptop);

        // The user sees "Struck out" on the laptop and stops; days 3-5 close while it's ended. Then the phone syncs.
        _world.Advance(TimeSpan.FromDays(3));
        await SyncAsync(phone);
        await phone.Service.StrikeOutAsync();
        (await phone.Sim.Tracking.GetAllEnrollmentsAsync()).Single().EndedAt.Should().BeNull("the on-time crosses reopened it");

        (await phone.Service.StrikeOutAsync()).Should().BeEmpty("days it couldn't be crossed (ended) never count");
        await SyncAsync(phone);
        await SyncAsync(laptop);
        (await laptop.Service.StrikeOutAsync()).Should().BeEmpty();
        (await laptop.Sim.Tracking.GetActiveEnrollmentsAsync()).Should().ContainSingle();
    }

    [TestMethod]
    public async Task DevicesDisagreeingOnReadOnly_SettleWithinADay()
    {
        ShowUp.Core.Tests.Entitlements.FakeEntitlementService pro = new() { IsPro = true };
        ShowUp.Core.Tests.Entitlements.FakeEntitlementService lapsed = new() { IsPro = false };
        var phone = Device("phone", pro);
        var laptop = Device("laptop", lapsed);
        var first = (await _catalog.GetProgramAsync("q"))!;
        var second = (await _catalog.GetProgramAsync("s"))!;
        var withStrikes = await phone.Service.EnrollAsync(first, first.Tracks[0], _today, TrackingMode.Lenient, strikes: true);
        _world.Advance(TimeSpan.FromMinutes(1));
        await phone.Service.EnrollAsync(second, second.Tracks[0], _today, TrackingMode.Lenient);
        await SyncAsync(phone);
        await SyncAsync(laptop);
        _world.Advance(TimeSpan.FromDays(1));

        List<string> rows = [];
        for (int round = 0; round < 4; round++)
        {
            _world.Advance(TimeSpan.FromMinutes(1));
            await laptop.Service.StrikeOutAsync();
            await SyncAsync(laptop);
            await SyncAsync(phone);
            _world.Advance(TimeSpan.FromMinutes(1));
            await phone.Service.StrikeOutAsync();
            await SyncAsync(phone);
            await SyncAsync(laptop);
            rows.Add(_world.Server.Rows("enrollments").Single(r => r["id"]!.GetValue<Guid>() == withStrikes.Id).ToJsonString());
        }

        // The laptop pauses once; the phone, which has Pro, doesn't resume on the pause's day. No further writes that day.
        (await phone.Sim.Tracking.GetAllEnrollmentsAsync()).Single(e => e.Id == withStrikes.Id).StrikesPausedOn.Should().Be(_today.AddDays(1));
        rows.Distinct().Should().ContainSingle("settled after the first round");
        (await phone.Sim.Engine.CountPendingAsync("alice")).Should().Be(0);
        (await laptop.Sim.Engine.CountPendingAsync("alice")).Should().Be(0);
    }

    [TestMethod]
    public async Task WesternDevice_NeverReopensWithoutANewCross()
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Prague", out var pragueZone))
        {
            Assert.Inconclusive("No Prague time zone on this machine.");
        }

        if (!TimeZoneInfo.TryFindSystemTimeZoneById("America/New_York", out var newYorkZone))
        {
            Assert.Inconclusive("No New York time zone on this machine.");
        }

        var prague = Device("prague", zone: pragueZone);
        var newYork = Device("ny", zone: newYorkZone);
        var program = (await _catalog.GetProgramAsync("s"))!;
        var today = DateOnly.FromDateTime(prague.Sim.Clock.GetLocalNow().DateTime);
        var active = await prague.Service.EnrollAsync(program, program.Tracks[0], today, TrackingMode.Strict, strikes: true);
        await SyncAsync(prague);
        await SyncAsync(newYork);

        // Nobody crosses days 0-2. Day 2 (Dec 12) closes Dec 13 12:00 Prague = 11:00 UTC.
        _world.Advance(new DateTimeOffset(2026, 12, 13, 11, 10, 0, TimeSpan.Zero) - _world.ServerClock.GetUtcNow());
        await SyncAsync(prague);
        (await prague.Service.StrikeOutAsync()).Should().Equal([active.Id]);
        await SyncAsync(prague);
        await SyncAsync(newYork);

        // A day later, in New York, with a sync after the end. As of the end (06:10 there) day 2 hadn't closed, but there's no cross.
        _world.Advance(TimeSpan.FromHours(30));
        await SyncAsync(newYork);
        await newYork.Service.StrikeOutAsync();

        var row = (await newYork.Sim.Tracking.GetAllEnrollmentsAsync()).Single();
        row.EndReason.Should().Be(EnrollmentEndReason.Failed, "no cross is no evidence");
        row.StrikesAtEnd.Should().Be("0;1;2");
    }

    [TestMethod]
    public async Task WesternDevice_ShowsTheStruckOutMomentWithAllThreeStrikes()
    {
        var prague = Device("prague", zone: TimeZoneInfo.FindSystemTimeZoneById("Europe/Prague"));
        var newYork = Device("ny", zone: TimeZoneInfo.FindSystemTimeZoneById("America/New_York"));
        var program = (await _catalog.GetProgramAsync("s"))!;
        var today = DateOnly.FromDateTime(prague.Sim.Clock.GetLocalNow().DateTime);
        var active = await prague.Service.EnrollAsync(program, program.Tracks[0], today, TrackingMode.Strict, strikes: true);
        await SyncAsync(prague);

        // Day 2 (Dec 12) closes Dec 13 12:00 in Prague, 6:00 in New York.
        _world.Advance(new DateTimeOffset(2026, 12, 13, 11, 10, 0, TimeSpan.Zero) - _world.ServerClock.GetUtcNow());
        await SyncAsync(prague);
        (await prague.Service.StrikeOutAsync()).Should().Equal([active.Id]);
        await SyncAsync(prague);
        await SyncAsync(newYork);
        _world.Advance(TimeSpan.FromHours(30));

        var struck = (await newYork.Service.GetStruckOutAsync())!;

        struck.Strikes.Days.Select(d => d.DayIndex).Should().Equal(0, 1, 2);
        struck.Strikes.Final.Should().NotBeNull("without it the moment never shows");
    }

    [TestMethod]
    public async Task PhoneWithOnTimeCrosses_ReopensOnThePullThatBringsTheEnd()
    {
        var phone = Device("phone");
        var laptop = Device("laptop");
        var active = await StartAsync(phone);
        await SyncAsync(phone);
        await SyncAsync(laptop);
        for (int day = 0; day < 3; day++)
        {
            await phone.Service.CrossAsync(active.Id, day, 0);
            _world.Advance(TimeSpan.FromDays(1));
        }

        _world.Advance(TimeSpan.FromMinutes(10));
        await SyncAsync(laptop);
        (await laptop.Service.StrikeOutAsync()).Should().Equal([active.Id]);
        await SyncAsync(laptop);

        // Two hours later the phone pulls the end; its own crosses prove it wrong at once.
        _world.Advance(TimeSpan.FromHours(2));
        await SyncAsync(phone);
        (await phone.Service.GetStruckOutAsync()).Should().BeNull("a program about to be reopened never offers Start again");
        await phone.Service.StrikeOutAsync();

        (await phone.Sim.Tracking.GetAllEnrollmentsAsync()).Single().EndedAt.Should().BeNull();
    }

    [TestMethod]
    public async Task Lenient_EvidenceForAGracedDay_Reopens()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US"); // weeks start Sunday
        try
        {
            var phone = Device("phone");
            var laptop = Device("laptop");
            var program = (await _catalog.GetProgramAsync("s"))!;
            var active = await phone.Service.EnrollAsync(program, program.Tracks[0], _today, TrackingMode.Lenient, strikes: true);
            await SyncAsync(phone);
            await SyncAsync(laptop);

            // Day 0 (Thursday Dec 10) crossed on time on the offline phone; days 1-4 missed.
            await phone.Service.CrossAsync(active.Id, 0, 0);

            // Laptop: Thu-Sat week, grace on day 0, strikes 1 and 2; from Sunday, grace on day 3, strike 4 (closes Tuesday noon).
            _world.Advance(new DateTimeOffset(2026, 12, 15, 12, 10, 0, TimeSpan.Zero) - _world.ServerClock.GetUtcNow());
            await SyncAsync(laptop);
            (await laptop.Service.StrikeOutAsync()).Should().Equal([active.Id]);
            (await laptop.Sim.Tracking.GetAllEnrollmentsAsync()).Single().StrikesAtEnd.Should().Be("1;2;4");
            await SyncAsync(laptop);

            // The phone's day 0 cross is the proof: the grace moves to day 1, so only days 2 and 4 strike.
            await SyncAsync(phone);
            (await phone.Service.GetStruckOutAsync()).Should().BeNull("a reopen is due, so no Struck out moment");
            await phone.Service.StrikeOutAsync();

            var row = (await phone.Sim.Tracking.GetAllEnrollmentsAsync()).Single();
            row.EndedAt.Should().BeNull();
            row.StrikesCarried.Should().Be("2;4");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    private Phone Device(string name, ShowUp.Core.Tests.Entitlements.FakeEntitlementService? entitlements = null, TimeZoneInfo? zone = null)
    {
        var sim = _world.AddDevice(name);
        if (zone is not null)
        {
            sim.Clock.SetLocalTimeZone(zone);
        }

        FakeSyncFreshness freshness = new();
        return new(sim, freshness, TestEnrollments.Create(sim.Tracking, _catalog, new WeakReferenceMessenger(), entitlements: entitlements, time: sim.Clock, freshness: freshness));
    }

    private async Task<ActiveEnrollment> StartAsync(Phone device)
    {
        var program = (await _catalog.GetProgramAsync("s"))!;
        return await device.Service.EnrollAsync(program, program.Tracks[0], _today, TrackingMode.Strict, strikes: true);
    }

    // A pass that starts now; what it pulled changed the database behind the service's back.
    private static async Task SyncAsync(Phone device)
    {
        var started = device.Sim.Clock.GetUtcNow();
        await device.Sim.SyncAsync();
        device.Freshness.Synced(started);
        device.Service.Invalidate();
    }

    private sealed record Phone(SimDevice Sim, FakeSyncFreshness Freshness, ActiveEnrollmentService Service);
}
