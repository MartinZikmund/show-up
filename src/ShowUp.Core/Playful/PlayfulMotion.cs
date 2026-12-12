namespace ShowUp.Core.Playful;

/// <summary>What a use site asks for.</summary>
public enum PlayfulPlayback
{
    Still,
    Once,
    Loop,
}

/// <summary>What actually shows, after reduced motion and high contrast have had their say.</summary>
public enum PlayfulPresentation
{
    Hidden,
    Fallback,
    Still,
    Once,
    Loop,
}

public static class PlayfulMotion
{
    /// <param name="isActive">False rests the animation on its still frame, e.g. a flame with no streak.</param>
    /// <param name="hasFallback">High contrast swaps in the system-coloured fallback, or hides decoration without one.</param>
    public static PlayfulPresentation Decide(PlayfulPlayback playback, bool isActive, bool animationsEnabled, bool highContrast, bool hasFallback)
    {
        if (highContrast)
        {
            return hasFallback ? PlayfulPresentation.Fallback : PlayfulPresentation.Hidden;
        }

        if (!animationsEnabled || !isActive)
        {
            return PlayfulPresentation.Still;
        }

        return playback switch
        {
            PlayfulPlayback.Once => PlayfulPresentation.Once,
            PlayfulPlayback.Loop => PlayfulPresentation.Loop,
            _ => PlayfulPresentation.Still,
        };
    }

    public static bool IsStreakAlive(int streak) => streak > 0;
}
