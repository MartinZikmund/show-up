using AwesomeAssertions;
using ShowUp.Core.Catalog;
using ShowUp.Core.Services;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class FinishedProgramDialogViewModelTests
{
    private static readonly DateOnly _today = new(2026, 11, 21);

    private readonly WorkoutProgram _tenDays = TestCatalog.Program("b", 1, [.. Enumerable.Repeat("run", 10)]) with { Name = "Beta" };
    private readonly WorkoutProgram _twoTracks = TestCatalog.Program("a", 1, "run", "run", "run") with
    {
        Name = "Alpha",
        Tracks =
        [
            new ProgramTrack("short", "Short", [new ProgramPhase("P", [new ScheduleWeek([new ScheduleDay([new("run")]), new ScheduleDay([new("run")])])])]),
            new ProgramTrack("long", "Long", [new ProgramPhase("P", [new ScheduleWeek([.. Enumerable.Repeat(new ScheduleDay([new("run")]), 5)])])]),
        ],
    };

    [TestMethod]
    public void Programs_AreSortedByName_AndNoneIsPicked()
    {
        var viewModel = Create();

        viewModel.Programs.Select(p => p.Name).Should().Equal("Alpha", "Beta");
        viewModel.SelectedProgram.Should().BeNull();
        viewModel.CanSave.Should().BeFalse();
    }

    [TestMethod]
    public void PickingAProgram_SelectsItsFirstTrack_AndFitsTheDatesToIt()
    {
        var viewModel = Create();

        viewModel.SelectedProgram = _tenDays;

        viewModel.SelectedTrack!.Id.Should().Be("t");
        viewModel.EndDate.Should().Be(_today);
        viewModel.StartDate.Should().Be(_today.AddDays(-9));
        viewModel.ShowSpanWarning.Should().BeFalse();
        viewModel.ShowTrackSelector.Should().BeFalse();
        viewModel.CanSave.Should().BeTrue();
    }

    [TestMethod]
    public void PickingAnotherTrack_RefitsTheStart()
    {
        var viewModel = Create();
        viewModel.SelectedProgram = _twoTracks;
        viewModel.ShowTrackSelector.Should().BeTrue();

        viewModel.SelectedTrack = _twoTracks.Tracks[1];

        viewModel.StartDate.Should().Be(_today.AddDays(-4));
    }

    [TestMethod]
    public void SpanNotMatchingTheTrack_WarnsButStillSaves()
    {
        var viewModel = Create();
        viewModel.SelectedProgram = _tenDays;

        viewModel.SetStartDate(_today.AddDays(-20));

        viewModel.ShowSpanWarning.Should().BeTrue();
        viewModel.SpanWarningText.Should().Be("FinishedProgramSpanWarningFormat(ProgramDays_Other(21),ProgramDays_Other(10))");
        viewModel.CanSave.Should().BeTrue();
    }

    [TestMethod]
    public void EndBeforeStart_BlocksSaving()
    {
        var viewModel = Create();
        viewModel.SelectedProgram = _tenDays;
        viewModel.SetStartDate(_today.AddDays(-5));

        viewModel.SetEndDate(_today.AddDays(-10));

        viewModel.HasDateError.Should().BeTrue();
        viewModel.ShowSpanWarning.Should().BeFalse();
        viewModel.CanSave.Should().BeFalse();
    }

    [TestMethod]
    public void NewFinish_StartUntouched_RefitsTheStart()
    {
        var viewModel = Create();
        viewModel.SelectedProgram = _tenDays;

        viewModel.SetEndDate(_today.AddDays(-30));

        viewModel.StartDate.Should().Be(_today.AddDays(-39));
        viewModel.ShowSpanWarning.Should().BeFalse();
    }

    [TestMethod]
    public void NewFinish_StartPicked_KeepsTheStart()
    {
        var viewModel = Create();
        viewModel.SelectedProgram = _tenDays;
        viewModel.SetStartDate(_today.AddDays(-50));

        viewModel.SetEndDate(_today.AddDays(-30));

        viewModel.StartDate.Should().Be(_today.AddDays(-50));
    }

    [TestMethod]
    public void EmptyTrack_NoSpanWarning()
    {
        var empty = _tenDays with { Id = "e", Name = "Empty", Tracks = [new ProgramTrack("t", "Track", [])] };
        FinishedProgramDialogViewModel viewModel = new([empty], track => track.Days.Count, _today, new FakeStringLocalizer());

        viewModel.SelectedProgram = empty;
        viewModel.SetStartDate(_today.AddDays(-3));

        viewModel.ShowSpanWarning.Should().BeFalse();
        viewModel.SpanWarningText.Should().BeEmpty();
    }

    [TestMethod]
    public void EndInTheFuture_FallsBackToToday()
    {
        var viewModel = Create();

        viewModel.SetEndDate(_today.AddDays(3));

        viewModel.EndDate.Should().Be(_today);
    }

    [TestMethod]
    public void ToEntry_CarriesTheChoices()
    {
        var viewModel = Create();
        viewModel.SelectedProgram = _twoTracks;
        viewModel.SelectedTrack = _twoTracks.Tracks[1];
        viewModel.SetEndDate(_today.AddDays(-100));
        viewModel.SetStartDate(_today.AddDays(-110));

        var entry = viewModel.ToEntry();

        entry.Should().Be(new FinishedProgramEntry(_twoTracks, _twoTracks.Tracks[1], _today.AddDays(-110), _today.AddDays(-100)));
    }

    private FinishedProgramDialogViewModel Create() =>
        new([_tenDays, _twoTracks], track => track.Days.Count, _today, new FakeStringLocalizer());
}
