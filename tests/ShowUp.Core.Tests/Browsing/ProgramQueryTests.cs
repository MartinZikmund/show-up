using System.Globalization;
using AwesomeAssertions;
using ShowUp.Core.Browsing;
using ShowUp.Core.Catalog;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.Browsing;

[TestClass]
public sealed class ProgramQueryTests
{
    private readonly CatalogBrowseState _state = new();

    private readonly ProgramCardViewModel[] _cards =
    [
        Card("Beast", publisher: "BODi", type: ProgramType.Strength, intensity: 3, minutes: 45, days: 84, family: "Body Beast"),
        Card("Couch", publisher: "NHS", type: ProgramType.Running, intensity: 1, minutes: 33, days: 63),
        Card("Insanity", publisher: "BODi", type: ProgramType.Cardio, intensity: 4, minutes: 46, days: 63, family: "Shaun T"),
        Card("Novice", publisher: "Hal Higdon", type: ProgramType.Running, intensity: 2, minutes: null, days: 56),
    ];

    [TestMethod]
    public void Apply_NothingChosen_ListsEverythingByName() =>
        Names().Should().Equal("Beast", "Couch", "Insanity", "Novice");

    [TestMethod]
    [DataRow("bea", "Beast")]
    [DataRow("higdon", "Novice")]
    [DataRow("shaun", "Insanity")]
    [DataRow("  NHS ", "Couch")]
    [DataRow("beast bodi", "Beast")]
    [DataRow("shaun insan", "Insanity")]
    public void Apply_Search_MatchesNamePublisherAndFamily(string search, string expected)
    {
        _state.Search = search;

        Names().Should().Equal(expected);
    }

    [TestMethod]
    public void Apply_ValuesOfOneFilter_WidenTheResult()
    {
        Choose(FilterKind.Publisher, "NHS");
        Choose(FilterKind.Publisher, "Hal Higdon");

        Names().Should().Equal("Couch", "Novice");
    }

    [TestMethod]
    public void Apply_DifferentFilters_NarrowTheResult()
    {
        Choose(FilterKind.Publisher, "BODi");
        Choose(FilterKind.Type, nameof(ProgramType.Cardio));
        Choose(FilterKind.Type, nameof(ProgramType.Running));

        Names().Should().Equal("Insanity");
    }

    [TestMethod]
    [DataRow(FilterKind.Intensity, "Easy", "Couch")]
    [DataRow(FilterKind.Length, "From31To45", "Beast,Couch")]
    [DataRow(FilterKind.Length, "Over45", "Insanity")]
    [DataRow(FilterKind.Duration, "From5To8Weeks", "Novice")]
    [DataRow(FilterKind.Duration, "From9To12Weeks", "Beast,Couch,Insanity")]
    public void Apply_Filter_KeepsTheMatching(FilterKind kind, string value, string expected)
    {
        Choose(kind, value);

        Names().Should().Equal(expected.Split(','));
    }

    [TestMethod]
    public void Apply_UnknownLength_NeverMatchesALengthFilter()
    {
        foreach (var band in Enum.GetNames<LengthBand>())
        {
            Choose(FilterKind.Length, band);
        }

        Names().Should().NotContain("Novice").And.HaveCount(3);
    }

    [TestMethod]
    [DataRow(ProgramSortKey.Name, true, "Novice,Insanity,Couch,Beast")]
    [DataRow(ProgramSortKey.Duration, false, "Novice,Couch,Insanity,Beast")]
    [DataRow(ProgramSortKey.Duration, true, "Beast,Couch,Insanity,Novice")]
    [DataRow(ProgramSortKey.Length, false, "Couch,Beast,Insanity,Novice")]
    [DataRow(ProgramSortKey.Length, true, "Insanity,Beast,Couch,Novice")]
    public void Apply_Sort_OrdersWithTiesByNameAndUnknownLengthLast(ProgramSortKey key, bool descending, string expected)
    {
        _state.SortKey = key;
        _state.Descending = descending;

        Names().Should().Equal(expected.Split(','));
    }

    [TestMethod]
    [DataRow("en-US", "Chisel,Hip,Zen")]
    [DataRow("cs-CZ", "Hip,Chisel,Zen")]
    public void Apply_NameSort_FollowsTheCulture(string culture, string expected)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

            ProgramQuery.Apply([Card("Zen"), Card("Hip"), Card("Chisel")], _state)
                .Select(c => c.Name).Should().Equal(expected.Split(','));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private void Choose(FilterKind kind, string value) => _state.Selected.Add(new(kind, value));

    private IEnumerable<string> Names() => ProgramQuery.Apply(_cards, _state).Select(c => c.Name);

    private static ProgramCardViewModel Card(
        string name,
        string publisher = "",
        ProgramType type = ProgramType.Mixed,
        int intensity = 0,
        int? minutes = null,
        int days = 30,
        string family = "") =>
        new(name, name, family, publisher, days, 1, "#000000", "ropes", VerificationLevel.Official, "", "", intensity, "", "", "", "", name, type, minutes);
}
