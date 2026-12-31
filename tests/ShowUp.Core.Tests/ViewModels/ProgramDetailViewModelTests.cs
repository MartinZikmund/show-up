using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ShowUp.Core.Catalog;
using ShowUp.Core.Navigation;
using ShowUp.Core.Storage;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.Tracking;
using ShowUp.Core.ViewModels;
using ShowUp.Services.Dialogs;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class ProgramDetailViewModelTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero));
    private readonly RecordingJournalDialogs _journalDialogs = new();
    private readonly RecordingEnrollmentService _enrollments = new();
    private readonly CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger _messenger = new();
    private readonly ShowUp.Core.Tests.Entitlements.FakeEntitlementService _entitlements = new();
    private readonly ShowUp.Core.Tests.CustomPrograms.FakeCustomProgramService _customPrograms = new();
    private readonly StubConfirmationDialogService _confirmation = new();
    private readonly RecordingSectionNavigator _navigator = new();
    private readonly RecordingNavigationService _navigation = new();
    private readonly RecordingDialogService _dialogs = new();
    private readonly ShowUp.Core.Tests.Entitlements.RecordingLauncher _launcher = new();
    private readonly RecordingCatchUpPrompt _catchUp = new();

    public ProgramDetailViewModelTests() => _time.SetLocalTimeZone(TimeZoneInfo.Utc);

    [TestMethod]
    public async Task Cover_ShowsPublisherIntensityAndPhoto()
    {
        var viewModel = await LoadAsync(TwoTracks() with { Id = "piyo", Publisher = "BODi", Intensity = ProgramIntensity.VeryHard });

        viewModel.CoverCaption.Should().Be("BODi");
        viewModel.IntensityText.Should().Be("IntensityVeryHard");
        viewModel.PhotoKey.Should().Be("yoga");
    }

    [TestMethod]
    public async Task Detail_DefaultTrack_IsFirst()
    {
        var viewModel = await LoadAsync(TwoTracks());

        viewModel.SelectedTrack!.Id.Should().Be("first");
        viewModel.ShowTrackSelector.Should().BeTrue();
    }

    [TestMethod]
    public async Task Detail_SingleTrack_HidesTheSelector()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run"));

        viewModel.ShowTrackSelector.Should().BeFalse();
    }

    [TestMethod]
    public async Task Detail_StartDate_DefaultsToToday()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run"));

        viewModel.StartDate!.Value.Date.Should().Be(new DateTime(2026, 11, 21));
    }

    [TestMethod]
    public async Task Detail_MinStartDate_GoesBackAsFarAsTheTrackIsLong()
    {
        var program = TwoTracks();
        var viewModel = await LoadAsync(program);
        viewModel.MinStartDate.Date.Should().Be(new DateTime(2026, 11, 19), "today is the last of three days");

        viewModel.SelectedTrack = program.Tracks[1];

        viewModel.MinStartDate.Date.Should().Be(new DateTime(2026, 11, 20));
    }

    [TestMethod]
    public async Task Detail_ClearingStartDate_FallsBackToToday()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run"));

        viewModel.StartDate = null;

        viewModel.StartDate!.Value.Date.Should().Be(new DateTime(2026, 11, 21));
    }

    [TestMethod]
    public async Task Detail_WeekPreview_JoinsSessionsAndMarksOptional()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run+abs?", "rest", "run", "run", "run", "run", "run", "abs"));

        viewModel.WeekPreviews.Should().HaveCount(2);
        var first = viewModel.WeekPreviews[0].Days;
        first[0].Text.Should().Be("Run + ProgramOptionalFormat(Abs)");
        first[1].IsRest.Should().BeTrue();
        viewModel.WeekPreviews[1].Days.Should().ContainSingle().Which.Text.Should().Be("Abs");
    }

    [TestMethod]
    public async Task Detail_WeekPreview_HidesPhaseNamedLikeItsWeek()
    {
        var program = TestCatalog.Program("p", 1, "run");
        ScheduleWeek Week() => new([new ScheduleDay([new ScheduledSession("run")])]);
        var track = program.Tracks[0] with { Phases = [new ProgramPhase("Week 1", [Week()]), new ProgramPhase("Build", [Week()])] };
        var viewModel = await LoadAsync(program with { Tracks = [track] });

        viewModel.WeekPreviews.Select(w => w.PhaseName).Should().Equal("", "Build");
    }

    [TestMethod]
    public async Task Detail_SelectingAnotherTrack_RebuildsThePreview()
    {
        var program = TwoTracks();
        var viewModel = await LoadAsync(program);

        viewModel.SelectedTrack = program.Tracks[1];

        viewModel.WeekPreviews.Should().ContainSingle().Which.Days.Should().HaveCount(2);
    }

    [TestMethod]
    public async Task Detail_CommunityProgram_OffersAPrefilledIssueLink()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run") with { Verification = VerificationLevel.Community, Name = "Insanity Unhinged" });

        viewModel.IsCommunityVerified.Should().BeTrue();
        viewModel.ReportIssueUri.AbsoluteUri.Should().Be("https://github.com/MartinZikmund/show-up/issues/new?title=Calendar%20issue%3A%20Insanity%20Unhinged");
    }

    [TestMethod]
    public async Task Start_NoActiveEnrollment_EnrollsAndGoesToCalendar()
    {
        var program = TwoTracks();
        var viewModel = await LoadAsync(program);
        viewModel.SelectedTrack = program.Tracks[1];
        viewModel.StartDate = new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero);

        await viewModel.StartAsync();

        _confirmation.Asked.Should().BeEmpty();
        _enrollments.Enrolled.Should().Be((program, program.Tracks[1], new DateOnly(2026, 11, 20)));
        _navigator.Sections.Should().Equal(NavigationSection.Calendar);
    }

    [TestMethod]
    public async Task Start_FreeWithActive_EndsAfterConfirm()
    {
        _enrollments.Active = ActiveOne();
        var viewModel = await LoadAsync(TestCatalog.Program("new", 1, "run"));

        await viewModel.StartAsync();

        _confirmation.Asked.Should().ContainSingle().Which.Text.Should().Contain("Program old r1").And.Contain("Program new r1");
        _confirmation.Destructive.Should().ContainSingle().Which.Confirm.Should().Be("ProgramReplaceConfirm");
        _enrollments.EndReason.Should().Be(EnrollmentEndReason.Abandoned);
        _enrollments.Calls.Should().Equal($"Replace:{EnrollmentEndReason.Abandoned}");
        _navigator.Sections.Should().Equal(NavigationSection.Calendar);
    }

    [TestMethod]
    public async Task Start_ProWithActive_StartsAlongside()
    {
        _entitlements.IsPro = true;
        _enrollments.Active = ActiveOne();
        var viewModel = await LoadAsync(TestCatalog.Program("new", 1, "run"));

        await viewModel.StartAsync();

        _confirmation.Asked.Should().BeEmpty();
        _enrollments.Calls.Should().Equal("Enroll");
        _enrollments.All.Should().ContainSingle("the running program stays");
        _navigator.Sections.Should().Equal(NavigationSection.Calendar);
    }

    [TestMethod]
    public async Task Start_ProRestartingARunningProgram_ReplacesIt()
    {
        _entitlements.IsPro = true;
        var running = ActiveOne();
        _enrollments.Active = running;
        var viewModel = await LoadAsync(TestCatalog.Program("old", 1, "run"));

        await viewModel.StartAsync();

        _confirmation.Asked.Should().ContainSingle();
        _enrollments.ReplacedId.Should().Be(running.Id);
    }

    [TestMethod]
    public async Task Start_FreeLapsedWithTwo_ReplacesThePrimary()
    {
        var primary = ActiveOne();
        var other = ActiveOne();
        _enrollments.All = [other, primary];
        _enrollments.PrimaryId = primary.Id;
        var viewModel = await LoadAsync(TestCatalog.Program("new", 1, "run"));

        await viewModel.StartAsync();

        _enrollments.ReplacedId.Should().Be(primary.Id);
    }

    [TestMethod]
    [DataRow(false, true, true)]
    [DataRow(true, true, false)]
    [DataRow(false, false, false)]
    public async Task Load_MultiProgramHint_ShowsForFreeWithAnotherProgram(bool isPro, bool hasActive, bool expected)
    {
        _entitlements.IsPro = isPro;
        _enrollments.Active = hasActive ? ActiveOne() : null;

        var viewModel = await LoadAsync(TestCatalog.Program("new", 1, "run"));

        viewModel.ShowMultiProgramHint.Should().Be(expected);
    }

    [TestMethod]
    public async Task Start_RestartingAReadOnlyProgram_RefusesWithMessage()
    {
        var primaryProgram = TestCatalog.Program("primary", 1, "run");
        ActiveEnrollment primary = new(new EnrollmentEntity { Id = Guid.NewGuid() }, primaryProgram, primaryProgram.Tracks[0], new EnrollmentCalendar(new DateOnly(2026, 11, 1), 1, []));
        var running = ActiveOne();
        _enrollments.All = [primary, running];
        _enrollments.ReadOnlyIds.Add(running.Id);
        var viewModel = await LoadAsync(running.Program);

        await viewModel.StartAsync();

        _dialogs.Shown.Should().ContainSingle().Which.Title.Should().Be("ProgramReadOnlyRestartTitle");
        _confirmation.Asked.Should().BeEmpty();
        _enrollments.Calls.Should().BeEmpty();
        viewModel.ShowMultiProgramHint.Should().BeTrue();
    }

    [TestMethod]
    public async Task MultiProgramHint_ProComesBack_Hides()
    {
        _enrollments.Active = ActiveOne();
        var viewModel = Create(new FakeCatalogService(TestCatalog.Program("new", 1, "run")));
        viewModel.OnNavigatedTo("new");
        await WaitForHintAsync(viewModel, true);

        _entitlements.SetPro(true);

        viewModel.ShowMultiProgramHint.Should().BeFalse();
    }

    [TestMethod]
    public async Task OpenResults_ActiveProgram_PassesItsIdWithoutSelecting()
    {
        var running = ActiveOne();
        _enrollments.Active = running;
        var viewModel = await LoadAsync(running.Program);

        viewModel.OpenResultsCommand.Execute(null);

        _navigation.Navigations.Should().ContainSingle().Which.Should().Be((typeof(ProgramResultsViewModel), (object?)running.Id));
        _enrollments.SelectedEnrollmentId.Should().BeNull();
    }

    [TestMethod]
    public async Task MultiProgramHint_PrimaryChosenAfterLapse_Updates()
    {
        var program = TestCatalog.Program("old", 1, "run");
        var running = ActiveOne();
        _enrollments.All = [running, ActiveOne()];
        _enrollments.ReadOnlyIds.Add(running.Id);
        var viewModel = Create(new FakeCatalogService(program));
        viewModel.OnNavigatedTo("old");
        await WaitForHintAsync(viewModel, true);

        _enrollments.ReadOnlyIds.Clear();
        _messenger.Send(new ShowUp.Core.Messages.TrackingChangedMessage());
        await WaitForHintAsync(viewModel, false);

        viewModel.ShowMultiProgramHint.Should().BeFalse("its program is writable again");
    }

    [TestMethod]
    public async Task DataChanged_ProgramGoneInThisAccount_ShowsNotFound()
    {
        var programs = new[] { TestCatalog.Program("custom-x", 1, "run") };
        var viewModel = Create(new FakeCatalogService(programs));
        viewModel.OnNavigatedTo("custom-x");
        await WaitUntilAsync(() => viewModel.Program is not null);

        // Signed in as someone without that custom program.
        programs[0] = TestCatalog.Program("custom-y", 1, "run");
        _messenger.Send(new ShowUp.Core.Messages.DataChangedMessage());
        await WaitUntilAsync(() => viewModel.IsNotFound);

        viewModel.IsNotFound.Should().BeTrue();
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        while (!condition())
        {
            await Task.Delay(5, timeout.Token);
        }
    }

    [TestMethod]
    public async Task Start_Declined_KeepsPrevious()
    {
        _enrollments.Active = ActiveOne();
        _confirmation.Result = ConfirmationResult.Denied;
        var viewModel = await LoadAsync(TestCatalog.Program("new", 1, "run"));

        await viewModel.StartAsync();

        _enrollments.Calls.Should().BeEmpty();
        _enrollments.Active.Should().NotBeNull();
        _navigator.Sections.Should().BeEmpty();
    }

    [TestMethod]
    public async Task GoBack_ReturnsToThePreviousPage()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run"));

        viewModel.GoBackCommand.Execute(null);

        _navigation.BackCount.Should().Be(1);
    }

    [TestMethod]
    public async Task Start_PassesThePinnedRevision()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 3, "run"));

        await viewModel.StartAsync();

        _enrollments.Enrolled!.Value.Program.Revision.Should().Be(3);
    }

    [TestMethod]
    public async Task Start_DateTooFarBack_IsClampedToTheMinimum()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run", "run", "run"));
        viewModel.StartDate = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        await viewModel.StartAsync();

        _enrollments.Enrolled!.Value.Start.Should().Be(new DateOnly(2026, 11, 19));
    }

    [TestMethod]
    public async Task Start_Today_DoesNotAskHowFar()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run", "run", "run"));

        await viewModel.StartAsync();

        _catchUp.Asked.Should().BeEmpty();
        _enrollments.Calls.Should().Equal("Enroll");
    }

    [TestMethod]
    public async Task Start_InThePast_AsksHowFarAndMarksThoseDays()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run", "run", "run", "run", "run") with { Name = "Insanity" });
        viewModel.StartDate = new DateTimeOffset(2026, 11, 18, 0, 0, 0, TimeSpan.Zero);
        _catchUp.Result = 2;

        await viewModel.StartAsync();

        _catchUp.Asked.Should().Equal(("Insanity", 3));
        _enrollments.Calls.Should().Equal("Enroll", "CatchUp:2");
        _navigator.Sections.Should().Equal(NavigationSection.Calendar);
    }

    [TestMethod]
    public async Task Start_StrictInThePast_NeverOffersToMarkDays()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run", "run", "run", "run", "run"));
        viewModel.StartDate = new DateTimeOffset(2026, 11, 18, 0, 0, 0, TimeSpan.Zero);
        viewModel.SelectedMode = TrackingMode.Strict;
        _catchUp.Result = 2;

        await viewModel.StartAsync();

        _catchUp.Asked.Should().BeEmpty();
        _enrollments.Calls.Should().Equal("Enroll");
        _enrollments.EnrolledMode.Should().Be(TrackingMode.Strict);
    }

    [TestMethod]
    public async Task Start_ThreeStrikes_IsPassedOn()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run"));
        viewModel.SelectedStrikes.Should().BeFalse("three strikes is off by default");
        viewModel.SelectedStrikes = true;

        await viewModel.StartAsync();

        _enrollments.EnrolledStrikes.Should().BeTrue();
    }

    [TestMethod]
    public async Task Start_DefaultMode_IsLenient()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run"));

        await viewModel.StartAsync();

        _enrollments.EnrolledMode.Should().Be(TrackingMode.Lenient);
    }

    [TestMethod]
    public async Task Start_InThePast_LeaveThemEmpty_StartsWithoutMarking()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run", "run", "run"));
        viewModel.StartDate = new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero);
        _catchUp.Result = 0;

        await viewModel.StartAsync();

        _enrollments.Calls.Should().Equal("Enroll");
    }

    [TestMethod]
    public async Task Start_InThePast_Cancelled_StartsNothing()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run", "run", "run"));
        viewModel.StartDate = new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero);
        _catchUp.Result = null;

        await viewModel.StartAsync();

        _enrollments.Calls.Should().BeEmpty();
        _navigator.Sections.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Start_ReplacingInThePast_MarksTheNewProgram()
    {
        _enrollments.Active = ActiveOne();
        var viewModel = await LoadAsync(TestCatalog.Program("new", 1, "run", "run", "run"));
        viewModel.StartDate = new DateTimeOffset(2026, 11, 19, 0, 0, 0, TimeSpan.Zero);
        _catchUp.Result = 2;

        await viewModel.StartAsync();

        _enrollments.Calls.Should().Equal("Replace:Abandoned", "CatchUp:2");
        _enrollments.CatchUps.Single().Enrollment.Should().NotBe(_enrollments.ReplacedId!.Value);
    }

    [TestMethod]
    public async Task Start_MarkingFails_StillStartsAndSaysSo()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run", "run", "run"));
        viewModel.StartDate = new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero);
        _catchUp.Result = 1;
        _enrollments.CatchUpFailure = new InvalidOperationException("disk full");

        await viewModel.StartAsync();

        _enrollments.Calls.Should().Equal("Enroll");
        _dialogs.Shown.Should().ContainSingle().Which.Title.Should().Be("ProgramCatchUpFailedTitle");
        _navigator.Sections.Should().Equal(NavigationSection.Calendar);
    }

    [TestMethod]
    public async Task Start_DateTooFarAhead_IsClampedToTheMaximum()
    {
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run"));
        viewModel.StartDate = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

        await viewModel.StartAsync();

        _enrollments.Enrolled!.Value.Start.Should().Be(new DateOnly(2027, 11, 21));
    }

    [TestMethod]
    public async Task Start_EnrollFails_ShowsAnErrorAndStaysPut()
    {
        _enrollments.EnrollFailure = new InvalidOperationException("disk full");
        var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run"));

        await viewModel.StartAsync();

        _dialogs.Shown.Should().ContainSingle().Which.Title.Should().Be("ProgramStartFailedTitle");
        _navigator.Sections.Should().BeEmpty();
        viewModel.StartCommand.CanExecute(null).Should().BeTrue();
    }

    [TestMethod]
    public async Task Start_EndFails_ShowsAnErrorInsteadOfCrashing()
    {
        _enrollments.Active = ActiveOne();
        _enrollments.EndFailure = new InvalidOperationException("gone");
        var viewModel = await LoadAsync(TestCatalog.Program("new", 1, "run"));

        await viewModel.StartAsync();

        _dialogs.Shown.Should().ContainSingle();
        _navigator.Sections.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Detail_UnknownProgram_ShowsNotFoundAndCannotStart()
    {
        ProgramDetailViewModel viewModel = Create(new FakeCatalogService());

        await viewModel.LoadAsync("nope");

        viewModel.IsNotFound.Should().BeTrue();
        viewModel.ShowContent.Should().BeFalse();
        viewModel.StartCommand.CanExecute(null).Should().BeFalse();
    }

    [TestMethod]
    public async Task Detail_Load_SelectsTheTrackBeforePublishingTheList()
    {
        var program = TwoTracks();
        ProgramDetailViewModel viewModel = Create(new FakeCatalogService(program));
        List<string?> order = [];
        viewModel.PropertyChanged += (_, e) => order.Add(e.PropertyName);

        await viewModel.LoadAsync(program.Id);

        order.IndexOf(nameof(ProgramDetailViewModel.SelectedTrack)).Should().BeLessThan(order.IndexOf(nameof(ProgramDetailViewModel.Tracks)));
    }

    private static WorkoutProgram TwoTracks()
    {
        var program = TestCatalog.Program("p", 1, "run", "run", "run");
        var second = new ProgramTrack("second", "Second", [new ProgramPhase("Ph", [new ScheduleWeek([new ScheduleDay([new ScheduledSession("abs")]), new ScheduleDay([new ScheduledSession("abs")])])])]);
        return program with { Tracks = [program.Tracks[0] with { Id = "first" }, second] };
    }

    private static ActiveEnrollment ActiveOne()
    {
        var old = TestCatalog.Program("old", 1, "run");
        return new ActiveEnrollment(new EnrollmentEntity { Id = Guid.NewGuid() }, old, old.Tracks[0], new EnrollmentCalendar(new DateOnly(2026, 11, 1), 1, []));
    }

    [TestMethod]
    public async Task Custom_Pro_CanEditDeleteAndStart()
    {
        var viewModel = await LoadAsync(Custom());

        viewModel.IsCustom.Should().BeTrue();
        viewModel.VerificationText.Should().Be("CustomProgramBadgeFormat(1)");
        viewModel.EditCommand.CanExecute(null).Should().BeTrue();
        viewModel.StartCommand.CanExecute(null).Should().BeTrue();
        viewModel.EditCommand.Execute(null);
        _navigation.Navigations.Should().ContainSingle().Which.Should().Be((typeof(ScheduleBuilderViewModel), (object?)"custom-a"));
    }

    [TestMethod]
    public async Task Custom_Lapsed_IsReadOnly()
    {
        _customPrograms.CanEdit = false;

        var viewModel = await LoadAsync(Custom());

        viewModel.ShowCustomLockedHint.Should().BeTrue();
        viewModel.EditCommand.CanExecute(null).Should().BeFalse();
        viewModel.StartCommand.CanExecute(null).Should().BeFalse();
    }

    [TestMethod]
    public async Task Delete_Lapsed_StillAllowed()
    {
        _customPrograms.CanEdit = false;
        var viewModel = await LoadAsync(Custom());

        viewModel.DeleteCommand.CanExecute(null).Should().BeTrue();
        await viewModel.DeleteAsync();

        _customPrograms.Deleted.Should().Equal("custom-a");
        _navigation.BackCount.Should().Be(1);
    }

    [TestMethod]
    public async Task Custom_ProComesBack_UnlocksEditing()
    {
        _customPrograms.CanEdit = false;
        var viewModel = await LoadAsync(Custom());
        viewModel.OnNavigatedTo(null);

        _customPrograms.CanEdit = true;
        _entitlements.SetPro(true);

        viewModel.EditCommand.CanExecute(null).Should().BeTrue();
    }

    [TestMethod]
    public async Task Delete_Confirmed_DeletesAndGoesBack()
    {
        var viewModel = await LoadAsync(Custom());

        await viewModel.DeleteAsync();

        _confirmation.Asked.Should().ContainSingle().Which.Text.Should().StartWith("CustomProgramDeleteMessageFormat");
        _confirmation.Destructive.Should().ContainSingle().Which.Confirm.Should().Be("Delete");
        _customPrograms.Deleted.Should().Equal("custom-a");
        _navigation.BackCount.Should().Be(1);
    }

    [TestMethod]
    public async Task Delete_Cancelled_KeepsTheProgram()
    {
        var viewModel = await LoadAsync(Custom());
        _confirmation.Result = ConfirmationResult.Denied;

        await viewModel.DeleteAsync();

        _customPrograms.Deleted.Should().BeEmpty();
        _navigation.BackCount.Should().Be(0);
    }

    [TestMethod]
    public async Task Links_AllThree_AreOfferedInOrder()
    {
        var viewModel = await LoadAsync(WithLinks(new ProgramLinks("https://pub.example/p", "https://watch.example/p", "https://shop.example/p")));

        viewModel.HasLinks.Should().BeTrue();
        viewModel.Links.Select(l => (l.Label, l.Uri.AbsoluteUri)).Should().Equal(
            ("ProgramLinkOfficial", "https://pub.example/p"),
            ("ProgramLinkStream", "https://watch.example/p"),
            ("ProgramLinkBuy", "https://shop.example/p"));
    }

    [TestMethod]
    public async Task Links_OnlyWhatTheCatalogHas()
    {
        var viewModel = await LoadAsync(WithLinks(new ProgramLinks(Stream: "https://watch.example/p")));

        viewModel.Links.Should().ContainSingle().Which.Label.Should().Be("ProgramLinkStream");
    }

    [TestMethod]
    public async Task Links_SameUrlTwice_IsShownOnce()
    {
        var viewModel = await LoadAsync(WithLinks(new ProgramLinks("https://pub.example/p", "https://pub.example/p")));

        viewModel.Links.Should().ContainSingle().Which.Label.Should().Be("ProgramLinkOfficial");
    }

    [TestMethod]
    public async Task Links_NoneInTheCatalog_HidesTheSection()
    {
        var viewModel = await LoadAsync(WithLinks(null));

        viewModel.HasLinks.Should().BeFalse();
        viewModel.Links.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Links_NonHttpsUrl_IsNeverOffered()
    {
        var viewModel = await LoadAsync(WithLinks(new ProgramLinks("http://pub.example/p", "javascript:alert(1)", "https://shop.example/p")));

        viewModel.Links.Should().ContainSingle().Which.Label.Should().Be("ProgramLinkBuy");
    }

    [TestMethod]
    public async Task OpenLink_LaunchesTheUrlInTheBrowser()
    {
        var viewModel = await LoadAsync(WithLinks(new ProgramLinks("https://pub.example/p", "https://watch.example/p")));

        await viewModel.OpenLinkCommand.ExecuteAsync(viewModel.Links[1]);

        _launcher.Launched.Should().Equal(new Uri("https://watch.example/p"));
    }

    [TestMethod]
    public async Task IndependenceNotice_NamesThePublisherAndTheProgram()
    {
        var viewModel = await LoadAsync(WithLinks(null));

        viewModel.ShowIndependenceNotice.Should().BeTrue();
        viewModel.IndependenceNotice.Should().Be("ProgramIndependenceNoticeFormat(Pub Co,Program p r1)");
    }

    [TestMethod]
    public async Task IndependenceNotice_CustomProgram_AndLinks_AreHidden()
    {
        var viewModel = await LoadAsync(Custom());

        viewModel.ShowIndependenceNotice.Should().BeFalse();
        viewModel.HasLinks.Should().BeFalse();
    }

    private static WorkoutProgram WithLinks(ProgramLinks? links) => TestCatalog.Program("p", 1, "run") with { Publisher = "Pub Co", Links = links };

    private static WorkoutProgram Custom() => TestCatalog.Program("custom-a", 7, "run") with { Verification = VerificationLevel.Custom };

    private async Task<ProgramDetailViewModel> LoadAsync(WorkoutProgram program)
    {
        ProgramDetailViewModel viewModel = Create(new FakeCatalogService(program));
        await viewModel.LoadAsync(program.Id);
        return viewModel;
    }

    private ProgramDetailViewModel Create(FakeCatalogService catalog) =>
        new(
            new PassThroughLocalizer(),
            catalog,
            _enrollments,
            _confirmation,
            _navigator,
            _navigation,
            _dialogs,
            _time,
            _journalDialogs,
            _entitlements,
            _customPrograms,
            _messenger,
            _launcher,
            _catchUp,
            NullLogger<ProgramDetailViewModel>.Instance);

    private static async Task WaitForHintAsync(ProgramDetailViewModel viewModel, bool expected)
    {
        TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProgramDetailViewModel.ShowMultiProgramHint) && viewModel.ShowMultiProgramHint == expected)
            {
                reached.TrySetResult();
            }
        };
        if (viewModel.ShowMultiProgramHint != expected)
        {
            await reached.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}
