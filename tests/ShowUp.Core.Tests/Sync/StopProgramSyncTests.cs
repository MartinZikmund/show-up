using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using ShowUp.Core.Storage;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Sync;

/// <summary>Stopping a program reaches the other devices like replacing one does.</summary>
[TestClass]
public sealed class StopProgramSyncTests
{
    private static readonly DateOnly _today = DateOnly.FromDateTime(SyncWorld.Start.UtcDateTime);

    private readonly FakeCatalogService _catalog = new(TestCatalog.Program("s", 1, "run", "run", "run", "run", "run"));

    [TestMethod]
    public async Task EndedOnOneDevice_IsStoppedOnTheOtherAndNeverStrikesOut()
    {
        await using SyncWorld world = new();
        var phone = world.AddDevice("phone");
        var laptop = world.AddDevice("laptop");
        var onPhone = TestEnrollments.Create(phone.Tracking, _catalog, new WeakReferenceMessenger(), time: phone.Clock);
        var onLaptop = TestEnrollments.Create(laptop.Tracking, _catalog, new WeakReferenceMessenger(), time: laptop.Clock);
        var program = (await _catalog.GetProgramAsync("s"))!;
        var active = await onPhone.EnrollAsync(program, program.Tracks[0], _today, TrackingMode.Strict, strikes: true);
        await onPhone.CrossAsync(active.Id, 0, 0);
        await phone.SyncAsync();
        await laptop.SyncAsync();

        world.Advance(TimeSpan.FromMinutes(1));
        await onPhone.EndAsync(active.Id, EnrollmentEndReason.Abandoned);
        await phone.SyncAsync();
        await laptop.SyncAsync();
        onLaptop.Invalidate();
        world.Advance(TimeSpan.FromDays(5));

        (await onLaptop.StrikeOutAsync()).Should().BeEmpty();
        (await onLaptop.GetAllAsync()).Should().BeEmpty();
        var ended = (await onLaptop.GetHistoryAsync()).Should().ContainSingle().Subject;
        ended.Enrollment.EndReason.Should().Be(EnrollmentEndReason.Abandoned);
        (await onLaptop.GetHistoryCompletionsAsync(ended.Id)).Should().ContainSingle();

        await onPhone.RemoveFromHistoryAsync(active.Id);
        await phone.SyncAsync();
        await laptop.SyncAsync();
        onLaptop.Invalidate();

        (await onLaptop.GetHistoryAsync()).Should().BeEmpty("removing it from history reaches the other device too");
        (await laptop.AllRowsAsync<CompletionEntity>()).Should().OnlyContain(c => c.DeletedAt != null);
        await laptop.SyncAsync();
        await phone.SyncAsync();
        onPhone.Invalidate();
        (await onPhone.GetHistoryAsync()).Should().BeEmpty("nothing the laptop had brings it back");
    }
}
