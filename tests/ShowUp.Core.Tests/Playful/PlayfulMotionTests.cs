using AwesomeAssertions;
using ShowUp.Core.Playful;

namespace ShowUp.Core.Tests.Playful;

[TestClass]
public class PlayfulMotionTests
{
    [TestMethod]
    [DataRow(PlayfulPlayback.Once, PlayfulPresentation.Once)]
    [DataRow(PlayfulPlayback.Loop, PlayfulPresentation.Loop)]
    [DataRow(PlayfulPlayback.Still, PlayfulPresentation.Still)]
    public void Decide_AnimationsOn_PlaysAsRequested(PlayfulPlayback playback, PlayfulPresentation expected) =>
        PlayfulMotion.Decide(playback, isActive: true, animationsEnabled: true, highContrast: false, hasFallback: false)
            .Should().Be(expected);

    [TestMethod]
    [DataRow(PlayfulPlayback.Once)]
    [DataRow(PlayfulPlayback.Loop)]
    public void Decide_ReducedMotion_ShowsTheStillFrame(PlayfulPlayback playback) =>
        PlayfulMotion.Decide(playback, isActive: true, animationsEnabled: false, highContrast: false, hasFallback: false)
            .Should().Be(PlayfulPresentation.Still);

    [TestMethod]
    public void Decide_Inactive_ShowsTheStillFrame() =>
        PlayfulMotion.Decide(PlayfulPlayback.Loop, isActive: false, animationsEnabled: true, highContrast: false, hasFallback: false)
            .Should().Be(PlayfulPresentation.Still);

    [TestMethod]
    public void Decide_HighContrastWithoutFallback_IsHidden() =>
        PlayfulMotion.Decide(PlayfulPlayback.Loop, isActive: true, animationsEnabled: true, highContrast: true, hasFallback: false)
            .Should().Be(PlayfulPresentation.Hidden);

    [TestMethod]
    public void Decide_HighContrastWithFallback_ShowsTheFallback() =>
        PlayfulMotion.Decide(PlayfulPlayback.Loop, isActive: true, animationsEnabled: false, highContrast: true, hasFallback: true)
            .Should().Be(PlayfulPresentation.Fallback);

    [TestMethod]
    [DataRow(0, false)]
    [DataRow(-1, false)]
    [DataRow(1, true)]
    [DataRow(30, true)]
    public void IsStreakAlive_PositiveStreak_IsAlive(int streak, bool expected) =>
        PlayfulMotion.IsStreakAlive(streak).Should().Be(expected);
}
