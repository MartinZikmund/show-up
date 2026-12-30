using AwesomeAssertions;
using ShowUp.Core.Achievements;
using ShowUp.Core.Marking;
using ShowUp.Core.Tests.ViewModels;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Tests.Marking;

[TestClass]
public sealed class CrossMomentRouterTests
{
    private static readonly Guid _program = Guid.NewGuid();
    private static readonly CrossMomentResult _drawn = CrossMomentResult.Drawn("ink");

    private readonly FakeCrossMoment _overlay = new() { DrawResult = CrossMomentResult.Drawn("overlay") };
    private readonly FakeSurface _photo = new();
    private readonly CrossMomentRouter _router;

    public CrossMomentRouterTests() => _router = new(_overlay);

    [TestMethod]
    public async Task Draw_TodayWithAPhoto_UsesThePhoto()
    {
        _router.Register(_photo);

        var result = await _router.DrawAsync(Request(Info()));

        result.Should().Be(_drawn);
        _photo.Drawn.Should().ContainSingle();
        _overlay.DrawRequests.Should().BeEmpty();
        _overlay.Shown.Should().BeEmpty("an ordinary day celebrates on the photo");
    }

    [TestMethod]
    public async Task Draw_PastDay_UsesTheOverlay()
    {
        _router.Register(_photo);

        await _router.DrawAsync(Request(Info() with { IsToday = false }));

        _photo.Drawn.Should().BeEmpty();
        _overlay.DrawRequests.Should().ContainSingle();
    }

    [TestMethod]
    public async Task Draw_AnotherProgram_UsesTheOverlay()
    {
        _router.Register(_photo);

        await _router.DrawAsync(Request(Info() with { EnrollmentId = Guid.NewGuid() }));

        _photo.Drawn.Should().BeEmpty();
        _overlay.DrawRequests.Should().ContainSingle();
    }

    [TestMethod]
    public async Task Draw_NoPhotoRegistered_UsesTheOverlay()
    {
        _router.Register(_photo).Dispose();

        await _router.DrawAsync(Request(Info()));

        _overlay.DrawRequests.Should().ContainSingle();
    }

    [TestMethod]
    public async Task Draw_WeekFinished_ShowsTheCelebrationWithTheDrawnInk()
    {
        _router.Register(_photo);

        await _router.DrawAsync(Request(WeekDone()) with { DrawnStrokesAfter = 0 });

        var shown = _overlay.Shown.Should().ContainSingle().Subject;
        shown.Inks.Should().Equal("ink");
        shown.StrokesAfter.Should().Be(0, "the drawn cross replaces the generated one");
        shown.Milestone.Should().NotBeNull();
    }

    [TestMethod]
    public async Task Draw_WeekFinishedWithDoItForMe_CelebratesTheGeneratedCross()
    {
        _photo.Result = CrossMomentResult.Auto;
        _router.Register(_photo);

        await _router.DrawAsync(Request(WeekDone()));

        var shown = _overlay.Shown.Should().ContainSingle().Subject;
        shown.Inks.Should().BeNull();
        shown.StrokesAfter.Should().Be(2);
    }

    [TestMethod]
    public async Task Draw_WeekFinishedWithTheSecondCross_KeepsTheFirstOne()
    {
        _router.Register(_photo);

        await _router.DrawAsync(new(WeekDone(), ["earlier"], 0));

        _overlay.Shown.Should().ContainSingle().Which.Inks.Should().Equal("earlier", "ink");
    }

    [TestMethod]
    public async Task Draw_WeekFinished_GivesThePhotoFocusOnceTheCelebrationCloses()
    {
        _overlay.Hold = new();
        _router.Register(_photo);

        await _router.DrawAsync(Request(WeekDone()));
        _photo.FocusTaken.Should().Be(0, "Esc and Enter belong to the celebration");

        _overlay.Hold.SetResult();
        _photo.FocusTaken.Should().Be(1);
    }

    [TestMethod]
    public async Task Draw_WeekFinished_ReturnsBeforeTheCelebrationCloses()
    {
        _overlay.Hold = new();
        _router.Register(_photo);

        var drawing = _router.DrawAsync(Request(WeekDone()));

        drawing.IsCompleted.Should().BeTrue("the cross is saved only after this returns");
        (await drawing).Should().Be(_drawn);
        _overlay.Hold.SetResult();
    }

    [TestMethod]
    public async Task Draw_Cancelled_ShowsNoCelebration()
    {
        _photo.Result = CrossMomentResult.Cancelled;
        _router.Register(_photo);

        var result = await _router.DrawAsync(Request(WeekDone()));

        result.Crossed.Should().BeFalse();
        _overlay.Shown.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Draw_SurfaceRemovedMeanwhile_IsCancelled()
    {
        _photo.Hold = new();
        var registration = _router.Register(_photo);
        var drawing = _router.DrawAsync(Request(WeekDone()));

        registration.Dispose();

        (await drawing).Should().Be(CrossMomentResult.Cancelled);
        _photo.Hold.SetResult(_drawn);
        _overlay.Shown.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Show_Today_UsesThePhoto()
    {
        _router.Register(_photo);

        await _router.ShowAsync(Info());

        _photo.Shown.Should().ContainSingle();
        _overlay.Shown.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Show_BadgeEarned_UsesTheOverlay()
    {
        _router.Register(_photo);

        await _router.ShowAsync(Info() with { Achievements = [AchievementCatalog.All[0]] });

        _overlay.Shown.Should().ContainSingle();
    }

    [TestMethod]
    public async Task Show_StruckOut_UsesTheOverlay()
    {
        _router.Register(_photo);

        await _router.ShowAsync(Info() with { StartAgain = () => Task.CompletedTask });

        _photo.Shown.Should().BeEmpty();
        _overlay.Shown.Should().ContainSingle();
    }

    private static CrossMomentInfo Info() => new(1, 7, "Run", 0, 2, 1, 1, 1, 1) { EnrollmentId = _program, IsToday = true };

    private static CrossMomentInfo WeekDone() => Info() with { Milestone = new Milestone(MilestoneKind.Week, "Phase", 1) };

    private static CrossMomentDrawRequest Request(CrossMomentInfo info) => new(info, [], 0);

    private sealed class FakeSurface : ICrossSurface
    {
        public CrossMomentResult Result { get; set; } = _drawn;

        public TaskCompletionSource<CrossMomentResult>? Hold { get; set; }

        public List<CrossMomentDrawRequest> Drawn { get; } = [];

        public List<CrossMomentInfo> Shown { get; } = [];

        public int FocusTaken { get; private set; }

        public void TakeFocus() => FocusTaken++;

        public bool CanShow(CrossMomentInfo info) => info.EnrollmentId == _program;

        public Task<CrossMomentResult> DrawAsync(CrossMomentDrawRequest request)
        {
            Drawn.Add(request);
            return Hold?.Task ?? Task.FromResult(Result);
        }

        public Task ShowAsync(CrossMomentInfo info)
        {
            Shown.Add(info);
            return Task.CompletedTask;
        }
    }
}
