using AwesomeAssertions;
using ShowUp.Core.Marking;

namespace ShowUp.Core.Tests.Marking;

[TestClass]
public sealed class PenThicknessTests
{
    [TestMethod]
    public void Scale_Medium_IsTheWidthTheAppAlwaysHad() => PenThickness.Medium.Scale().Should().Be(1);

    [TestMethod]
    public void Scale_ThinAndThick_BracketMedium()
    {
        PenThickness.Thin.Scale().Should().BeApproximately(0.45, 0.0001);
        PenThickness.Thick.Scale().Should().BeApproximately(1.5, 0.0001);
    }
}
