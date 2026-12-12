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

    private readonly FakeCatalogService _catalog = new(TestCatalog.Program("s", 1, "run", "run", "run", "run", "run", "run", "run", "run"));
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

    private Phone Device(string name)
    {
        var sim = _world.AddDevice(name);
        FakeSyncFreshness freshness = new();
        return new(sim, freshness, TestEnrollments.Create(sim.Tracking, _catalog, new WeakReferenceMessenger(), time: sim.Clock, freshness: freshness));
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
