namespace ShowUp.Core.Playful;

/// <param name="UsageKey">Resource key for what the work does in the app.</param>
public sealed record Credit(string Name, string Author, string LicenseName, Uri Source, Uri License, string UsageKey);

/// <summary>Settings → About → Credits. Keep in step with THIRD-PARTY-NOTICES.md (a test checks the sources).</summary>
public static class Credits
{
    public static IReadOnlyList<Credit> All { get; } =
    (Credit[])[
        new(
            "Animated Noto Emoji",
            "Google",
            "CC BY 4.0",
            new("https://googlefonts.github.io/noto-emoji-animation/"),
            new("https://creativecommons.org/licenses/by/4.0/"),
            "Credit_NotoEmoji_Usage"),
        new(
            "Noto Emoji",
            "Google",
            "Apache 2.0",
            new("https://github.com/googlefonts/noto-emoji"),
            new("https://www.apache.org/licenses/LICENSE-2.0"),
            "Credit_NotoEmojiStill_Usage"),
        new(
            "Sofia Sans",
            "The Sofia Sans Project Authors",
            "SIL OFL 1.1",
            new("https://github.com/lettersoup/Sofia-Sans"),
            new("https://openfontlicense.org/open-font-license-official-text/"),
            "Credit_SofiaSans_Usage"),
        new(
            "Windows Community Toolkit",
            ".NET Foundation and Contributors",
            "MIT",
            new("https://github.com/CommunityToolkit/Windows"),
            new("https://github.com/CommunityToolkit/Windows/blob/main/License.md"),
            "Credit_CommunityToolkit_Usage"),
        new(
            "Lottie-Windows",
            ".NET Foundation and Contributors",
            "MIT",
            new("https://github.com/CommunityToolkit/Lottie-Windows"),
            new("https://github.com/CommunityToolkit/Lottie-Windows/blob/main/LICENSE.md"),
            "Credit_LottieWindows_Usage"),
        new(
            "Win2D",
            "Microsoft",
            "MIT",
            new("https://github.com/microsoft/Win2D"),
            new("https://github.com/microsoft/Win2D/blob/winappsdk/main/LICENSE.txt"),
            "Credit_Win2D_Usage"),
    ];
}
