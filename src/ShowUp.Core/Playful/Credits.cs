using ShowUp.Core.Catalog;

namespace ShowUp.Core.Playful;

/// <param name="UsageKey">Resource key for what the work does in the app.</param>
public sealed record Credit(string Name, string Author, string LicenseName, Uri Source, Uri License, string UsageKey);

/// <param name="PhotoKey">The photo's key in <see cref="ProgramPhotos"/>; "Photo_" + key is its name in the resources.</param>
public sealed record PhotoCredit(string PhotoKey, string Author, Uri Source);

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

    public static Uri PhotoLicense { get; } = new("https://creativecommons.org/publicdomain/zero/1.0/");

    public static IReadOnlyList<PhotoCredit> Photos { get; } =
    (PhotoCredit[])[
        new("ropes", "Scott Webb", new("https://stocksnap.io/photo/girl-woman-MRTPJW5I7U")),
        new("headphones", "Leeroy", new("https://stocksnap.io/photo/bodybuilder-muscles-O8HQW8Q465")),
        new("kick", "Khusen Rustamov", new("https://stocksnap.io/photo/girl-kickboxing-CBZ63WHPRO")),
        new("yoga", "Matt Moloney", new("https://stocksnap.io/photo/yoga-woman-F1W6UYF8HR")),
        new("run", "Wyncliffe", new("https://stocksnap.io/photo/jogging-person-MOCYVPKFSG")),
        new("back", "Scott Webb", new("https://stocksnap.io/photo/girl-woman-ZFIQC5CZRP")),
        new("barbell", "Łukasz Popardowski", new("https://stocksnap.io/photo/weights-fitness-3H89EH3WIJ")),
        new("steps", "Direct Media", new("https://stocksnap.io/photo/fitness-runner-OJRAM6WIRV")),
        new("pushup", "Direct Media", new("https://stocksnap.io/photo/push-ups-JULNNLCZ8X")),
        new("jump", "Joshua Earle", new("https://stocksnap.io/photo/valley-cliff-Q0RDNV0WUK")),
        new("ring", "Skitter Photo", new("https://stocksnap.io/photo/kickboxing-fighting-7683881689")),
        new("handstand", "Spencer Selover", new("https://stocksnap.io/photo/man-handstand-93SV2CNFGG")),
    ];
}
