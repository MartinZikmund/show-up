using System.Globalization;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using ShowUp.Core.Browsing;
using ShowUp.Core.Catalog;
using ShowUp.Core.Localization;
using ShowUp.Core.Tests.CustomPrograms;
using ShowUp.Core.Tests.Entitlements;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class ProgramsViewModelTests
{
    private readonly RecordingNavigationService _navigation = new();
    private readonly FakeCustomProgramService _customPrograms = new();
    private readonly FakeEntitlementService _entitlements = new() { IsPro = true };
    private readonly CatalogBrowseState _browseState = new();

    [TestMethod]
    public async Task Filter_ByName_IsCaseInsensitive()
    {
        var viewModel = await LoadAsync(Program("insanity", "Insanity", "Insanity"), Program("p90x", "P90X", "P90X"));

        viewModel.Filters.Search = "INSAN";

        viewModel.Programs.Should().ContainSingle().Which.Id.Should().Be("insanity");
    }

    [TestMethod]
    public async Task Filter_MatchesThePublisherToo()
    {
        var viewModel = await LoadAsync(
            Program("insanity", "Insanity", "Insanity") with { Publisher = "BODi" },
            Program("novice-5k", "Novice 5K", "Hal Higdon") with { Publisher = "Hal Higdon" });

        viewModel.Filters.Search = "higdon";

        viewModel.Programs.Should().ContainSingle().Which.Id.Should().Be("novice-5k");
    }

    [TestMethod]
    public async Task Programs_Card_HasThePhotoOfItsProgram()
    {
        var viewModel = await LoadAsync(Program("insanity-max-30", "Insanity Max:30", "Insanity"));

        viewModel.Programs.Single().PhotoKey.Should().Be("ropes");
    }

    [TestMethod]
    public async Task Card_Facts_ComeFromTheLongestTrack()
    {
        var program = TestCatalog.Program("p", 1, "run+abs", "rest", "run+abs") with { Publisher = "BODi", Intensity = ProgramIntensity.Hard };

        var card = (await LoadAsync(program)).Programs.Single();

        card.Publisher.Should().Be("BODi");
        card.DaysText.Should().Be("ProgramDays_Other(3)");
        card.AverageText.Should().Be("ProgramMinutesFormat(45)");
        card.IntensityText.Should().Be("IntensityHard");
        card.IntensityLevel.Should().Be(3);
        card.AutomationName.Should().Contain("BODi").And.Contain("ProgramAverageFormat(45)").And.Contain("IntensityFormat(IntensityHard)");
    }

    [TestMethod]
    public async Task Card_UnknownLengthAndIntensity_SaysSoAndHidesIt()
    {
        var card = (await LoadAsync(TestCatalog.Program("p", 1, "rest"))).Programs.Single();

        card.AverageText.Should().Be("ProgramLengthVaries");
        card.HasIntensity.Should().BeFalse();
    }

    [TestMethod]
    public async Task Filter_NoMatch_FlagsEmptyResult()
    {
        var viewModel = await LoadAsync(Program("insanity", "Insanity", "Insanity"));

        viewModel.Filters.Search = "zzz";

        viewModel.Programs.Should().BeEmpty();
        viewModel.HasNoMatches.Should().BeTrue();
    }

    [TestMethod]
    public async Task Filters_ChosenBeforeLeaving_StillApplyOnTheWayBack()
    {
        var first = await LoadAsync(Program("insanity", "Insanity", "Insanity"), Program("p90x", "P90X", "P90X"));
        first.Filters.Search = "p90";

        var second = await LoadAsync(Program("insanity", "Insanity", "Insanity"), Program("p90x", "P90X", "P90X"));

        second.Filters.Search.Should().Be("p90");
        second.Programs.Should().ContainSingle().Which.Id.Should().Be("p90x");
    }

    [TestMethod]
    public async Task Filters_DoNotTouchMySchedules()
    {
        var custom = Program("custom-a", "Mine", "") with { Verification = VerificationLevel.Custom };
        var viewModel = await LoadAsync(Program("insanity", "Insanity", "Insanity"), custom);

        viewModel.Filters.Search = "zzz";

        viewModel.Programs.Should().BeEmpty();
        viewModel.CustomPrograms.Should().ContainSingle();
    }

    [TestMethod]
    public async Task Card_CarriesWhatTheFiltersNeed()
    {
        var card = (await LoadAsync(TestCatalog.Program("p", 1, "run+abs", "rest", "run+abs"))).Programs.Single();

        card.Type.Should().Be(ProgramType.Mixed);
        card.AverageMinutes.Should().Be(45);
    }

    [TestMethod]
    public async Task Card_TotalDays_IsTheLongestTrack()
    {
        var program = Program("p", "P", "F");
        var longer = new ProgramTrack("long", "Long", [new ProgramPhase("Ph", [new ScheduleWeek(Enumerable.Repeat(new ScheduleDay([new ScheduledSession("run")]), 7).ToList())])]);
        program = program with { Tracks = [program.Tracks[0], longer] };

        var viewModel = await LoadAsync(program);

        var card = viewModel.Programs.Single();
        card.TotalDays.Should().Be(7);
        card.TrackCount.Should().Be(2);
    }

    [TestMethod]
    public async Task Open_NavigatesToDetailWithProgramId()
    {
        var viewModel = await LoadAsync(Program("insanity", "Insanity", "Insanity"));

        viewModel.OpenCommand.Execute(viewModel.Programs.Single());

        var navigation = _navigation.Navigations.Should().ContainSingle().Subject;
        navigation.ViewModel.Should().Be(typeof(ProgramDetailViewModel));
        navigation.Parameter.Should().Be("insanity");
    }

    [TestMethod]
    [DataRow("cs", 1, PluralCategory.One)]
    [DataRow("cs", 2, PluralCategory.Few)]
    [DataRow("cs", 4, PluralCategory.Few)]
    [DataRow("cs", 5, PluralCategory.Other)]
    [DataRow("cs", 0, PluralCategory.Other)]
    [DataRow("cs", 100, PluralCategory.Other)]
    [DataRow("en", 1, PluralCategory.One)]
    [DataRow("en", 2, PluralCategory.Other)]
    public void CategoryFor_PicksTheRightForm(string culture, int count, PluralCategory expected) =>
        PluralForms.CategoryFor(CultureInfo.GetCultureInfo(culture), count).Should().Be(expected);

    [TestMethod]
    public async Task Card_Summary_UsesThePluralFormOfTheUiCulture()
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("cs");
            var viewModel = await LoadAsync(TestCatalog.Program("p", 1, "run", "run", "run") with { Name = "P" });

            viewModel.Programs.Single().SummaryText.Should().Contain("ProgramDays_Few(3)").And.Contain("ProgramTracks_One(1)");
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [TestMethod]
    public async Task Card_Automation_NamesTheProgramSummaryAndVerification()
    {
        var viewModel = await LoadAsync(Program("insanity", "Insanity", "Insanity"));

        var card = viewModel.Programs.Single();

        card.AutomationId.Should().Be("ProgramCard_insanity");
        card.AutomationName.Should().StartWith("Insanity").And.EndWith(", VerificationOfficial");
    }

    [TestMethod]
    public void KeyFor_AppendsTheCategory() =>
        PluralForms.KeyFor(CultureInfo.GetCultureInfo("cs"), "ProgramDays", 3).Should().Be("ProgramDays_Few");

    [TestMethod]
    public async Task Load_CustomPrograms_ListedApartWithTheirVersion()
    {
        _customPrograms.VersionNumber = 3;
        var custom = Program("custom-a", "Mine", "") with { Verification = VerificationLevel.Custom };

        var viewModel = await LoadAsync(Program("insanity", "Insanity", "Insanity"), custom);

        viewModel.Programs.Select(p => p.Id).Should().Equal("insanity");
        var card = viewModel.CustomPrograms.Should().ContainSingle().Subject;
        card.IsCustom.Should().BeTrue();
        card.VerificationText.Should().Be("CustomProgramBadgeFormat(3)");
        card.Publisher.Should().Be("CustomProgramFamily");
        viewModel.HasCustomPrograms.Should().BeTrue();
    }

    [TestMethod]
    public async Task NewSchedule_Pro_OpensTheBuilder()
    {
        var viewModel = await LoadAsync();

        viewModel.NewScheduleCommand.Execute(null);

        _navigation.Navigations.Should().ContainSingle().Which.Should().Be((typeof(ScheduleBuilderViewModel), (object?)null));
    }

    [TestMethod]
    public async Task NewSchedule_Free_IsGated()
    {
        _customPrograms.CanEdit = false;

        var viewModel = await LoadAsync();

        viewModel.NewScheduleCommand.CanExecute(null).Should().BeFalse();
        viewModel.ShowScheduleGate.Should().BeTrue();
    }

    private static WorkoutProgram Program(string id, string name, string family) =>
        TestCatalog.Program(id, 1, "run", "run") with { Name = name, Family = family };

    private ProgramsViewModel Create(params WorkoutProgram[] programs) =>
        new(new PassThroughLocalizer(), new FakeCatalogService(programs), _customPrograms, _entitlements, _navigation, _browseState, NullLogger<ProgramsViewModel>.Instance);

    private async Task<ProgramsViewModel> LoadAsync(params WorkoutProgram[] programs)
    {
        var viewModel = Create(programs);
        await viewModel.LoadAsync();
        return viewModel;
    }
}
