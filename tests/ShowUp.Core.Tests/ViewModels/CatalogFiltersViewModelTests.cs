using AwesomeAssertions;
using ShowUp.Core.Browsing;
using ShowUp.Core.Catalog;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class CatalogFiltersViewModelTests
{
    private readonly CatalogBrowseState _state = new();

    [TestMethod]
    public void SetCatalog_OffersOnlyValuesThatOccur()
    {
        var filters = Create();

        filters.Publishers.Options.Select(o => o.Label).Should().Equal("BODi", "NHS");
        filters.Types.Options.Select(o => o.Label).Should().Equal("ProgramTypeStrength", "ProgramTypeRunning");
        filters.Intensities.Options.Select(o => o.Label).Should().Equal("IntensityEasy", "IntensityHard");
        filters.Lengths.Options.Select(o => o.Label).Should().Equal("LengthFrom31To45");
        filters.Durations.Options.Select(o => o.Label).Should().Equal("DurationFrom9To12Weeks");
    }

    [TestMethod]
    public void Selecting_Option_AddsAChipAndRaisesChanged()
    {
        var filters = Create();
        int changes = 0;
        filters.Changed += (_, _) => changes++;

        filters.Publishers.Options[0].IsSelected = true;

        changes.Should().Be(1);
        filters.ActiveCount.Should().Be(1);
        filters.HasChips.Should().BeTrue();
        filters.CanClear.Should().BeTrue();
        filters.Chips.Should().ContainSingle().Which.Label.Should().Be("BODi");
        filters.Apply().Select(c => c.Id).Should().Equal("beast");
    }

    [TestMethod]
    public void IntensityChip_NamesWhatItIsAbout()
    {
        var filters = Create();

        filters.Intensities.Options[0].IsSelected = true;

        filters.Chips.Single().Label.Should().Be("IntensityFormat(IntensityEasy)");
    }

    [TestMethod]
    public void RemovingAChip_UnchecksItsOption()
    {
        var filters = Create();
        filters.Publishers.Options[0].IsSelected = true;

        filters.Chips.Single().RemoveCommand.Execute(null);

        filters.Publishers.Options[0].IsSelected.Should().BeFalse();
        filters.Chips.Should().BeEmpty();
        _state.Selected.Should().BeEmpty();
    }

    [TestMethod]
    public void ClearAll_DropsFiltersAndSearchButKeepsTheSort()
    {
        var filters = Create();
        filters.IsSortByLength = true;
        filters.Search = "beast";
        filters.Publishers.Options[0].IsSelected = true;
        int changes = 0;
        filters.Changed += (_, _) => changes++;

        filters.ClearAllCommand.Execute(null);

        changes.Should().Be(1);
        filters.Search.Should().BeEmpty();
        filters.CanClear.Should().BeFalse();
        filters.IsSortByLength.Should().BeTrue();
        filters.Apply().Should().HaveCount(2);
    }

    [TestMethod]
    public void Search_Alone_CanBeCleared()
    {
        var filters = Create();

        filters.Search = "beast";

        filters.CanClear.Should().BeTrue();
        filters.HasChips.Should().BeFalse();
    }

    [TestMethod]
    public void Apply_SaysHowManyMatch()
    {
        var filters = Create();

        filters.Apply();
        filters.ResultText.Should().Be("ProgramsCount_Other(2)");

        filters.Search = "beast";
        filters.Apply();
        filters.ResultText.Should().Be("ProgramsCount_One(1)");
    }

    [TestMethod]
    public void Sort_PickingKeyAndDirection_UpdatesTheFlags()
    {
        var filters = Create();

        filters.IsSortByName.Should().BeTrue();
        filters.IsAscending.Should().BeTrue();

        filters.IsSortByDuration = true;
        filters.IsDescending = true;

        filters.IsSortByDuration.Should().BeTrue();
        filters.IsSortByName.Should().BeFalse();
        filters.IsAscending.Should().BeFalse();
        filters.SortText.Should().Be("SortByDuration");
        filters.AscendingText.Should().Be("SortShortestFirst");
        filters.SortAutomationName.Should().Be("SortAutomationFormat(SortByDuration,SortLongestFirst)");
    }

    [TestMethod]
    public void NewInstance_SameState_RestoresEverything()
    {
        var first = Create();
        first.Search = "b";
        first.Publishers.Options[0].IsSelected = true;
        first.IsSortByDuration = true;
        first.IsDescending = true;

        var second = Create();

        second.Search.Should().Be("b");
        second.Publishers.Options[0].IsSelected.Should().BeTrue();
        second.ActiveCount.Should().Be(1);
        second.IsSortByDuration.Should().BeTrue();
        second.IsDescending.Should().BeTrue();
    }

    [TestMethod]
    public void SetCatalog_ChosenValueThatNoLongerOccurs_IsForgotten()
    {
        _state.Selected.Add(new(FilterKind.Publisher, "Gone"));

        var filters = Create();

        _state.Selected.Should().BeEmpty();
        filters.ActiveCount.Should().Be(0);
    }

    private CatalogFiltersViewModel Create()
    {
        CatalogFiltersViewModel filters = new(new PassThroughLocalizer(), _state);
        filters.SetCatalog(
        [
            new("couch", "Couch", "", "NHS", 63, 1, "#000000", "run", VerificationLevel.Official, "", "", 1, "", "", "", "", "", ProgramType.Running, 33),
            new("beast", "Beast", "", "BODi", 84, 1, "#000000", "back", VerificationLevel.Official, "", "", 3, "", "", "", "", "", ProgramType.Strength, 45),
        ]);
        return filters;
    }
}
