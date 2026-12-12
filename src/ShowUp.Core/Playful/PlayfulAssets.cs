namespace ShowUp.Core.Playful;

/// <summary>The bundled Lottie animations (Animated Noto Emoji, CC BY 4.0; see THIRD-PARTY-NOTICES.md).</summary>
public enum PlayfulAsset
{
    Fire,
    PartyPopper,
    Seedling,
    Sunrise,
    GemStone,
}

public static class PlayfulAssets
{
    public const string Folder = "Assets/Animations";

    public static string FileName(PlayfulAsset asset) => Info(asset).FileName;

    public static Uri Uri(PlayfulAsset asset) => new($"ms-appx:///{Folder}/{FileName(asset)}");

    /// <summary>
    /// Where the Noto "rest" marker sits (0..1): the frame that looks like the static emoji. Reduced motion shows it,
    /// and a single play starts and ends there.
    /// </summary>
    public static double RestProgress(PlayfulAsset asset) => Info(asset) is var info ? (double)info.RestFrame / info.FrameCount : 0;

    // RestFrame is the "rest" marker's tm, FrameCount the file's op - ip (a test reads both from the JSON).
    private static (string FileName, int RestFrame, int FrameCount) Info(PlayfulAsset asset) => asset switch
    {
        PlayfulAsset.Fire => ("fire.json", 0, 65),
        PlayfulAsset.PartyPopper => ("party_popper.json", 25, 92),
        PlayfulAsset.Seedling => ("seedling.json", 243, 345),
        PlayfulAsset.Sunrise => ("sunrise.json", 138, 300),
        PlayfulAsset.GemStone => ("gem_stone.json", 79, 80),
        _ => throw new ArgumentOutOfRangeException(nameof(asset), asset, null),
    };
}
