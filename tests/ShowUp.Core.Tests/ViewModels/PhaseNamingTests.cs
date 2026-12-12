using AwesomeAssertions;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class PhaseNamingTests
{
    [TestMethod]
    [DataRow("Week 1", "Týden 1", 1, true)]
    [DataRow("týden 2", "Týden 2", 2, true)]
    [DataRow("week 3", "Week 3", 3, true)]
    [DataRow("Week 2", "Week 3", 3, false)]
    [DataRow("Build", "Week 1", 1, false)]
    public void RepeatsWeekLabel_Names_MatchesEitherSpelling(string phase, string label, int number, bool expected) =>
        PhaseNaming.RepeatsWeekLabel(phase, label, number).Should().Be(expected);
}
