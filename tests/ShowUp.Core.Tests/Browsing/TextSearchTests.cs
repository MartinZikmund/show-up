using AwesomeAssertions;
using ShowUp.Core.Browsing;

namespace ShowUp.Core.Tests.Browsing;

[TestClass]
public sealed class TextSearchTests
{
    [TestMethod]
    [DataRow("7-Minute Workout: 30 Days", "7 minute")]
    [DataRow("7-Minute Workout: 30 Days", "7minute")]
    [DataRow("Couch to 5K", "couch 5k")]
    [DataRow("Insanity MAX:30", "max 30")]
    [DataRow("Insanity MAX:30", "max30")]
    [DataRow("Insanity MAX:30", "30 insanity")]
    [DataRow("Focus T25", "t-25")]
    [DataRow("Hip Hop Abs", "hiphop")]
    [DataRow("Ranní jóga", "RANNI JOGA")]
    [DataRow("Body Beast", "eas")]
    [DataRow("Body Beast", "  ")]
    public void Matches_EveryWordSomewhere_True(string text, string query) =>
        TextSearch.Matches(TextSearch.Normalize(text), TextSearch.Normalize(query)).Should().BeTrue();

    [TestMethod]
    [DataRow("Insanity MAX:30", "max 31")]
    [DataRow("Couch to 5K", "couch insanity")]
    public void Matches_AWordIsMissing_False(string text, string query) =>
        TextSearch.Matches(TextSearch.Normalize(text), TextSearch.Normalize(query)).Should().BeFalse();
}
