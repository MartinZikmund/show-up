# Playful assets: animations and their licenses

The small animated emoji in the app (the streak flame, the milestone party popper, the empty-page seedling and
sunrise, the Pro gem) are Lottie files played by one control, `PlayfulAnimation`. This page covers using it, adding an
animation, and which licenses are allowed in.

## Where they show

| Where | Asset | Playback |
|---|---|---|
| Calendar header, next to the streak | Fire | Loops while the streak is above 0; still frame at 0 |
| Cross moment caption, next to the streak | Fire | Once, when the caption appears |
| Cross moment, a finished week, phase or program | Party popper | Once, above the headline; the paper confetti still falls |
| Calendar, no program yet | Seedling | Once |
| History, nothing yet | Sunrise | Once |
| Pro page header | Gem stone | Once |

The Today panel keeps the plain vector flame: it can list several programs, and a row of flickering flames is not
calm. Achievement badges (#120) are a follow-up once achievements land.

## Using the control

```xml
<controls:PlayfulAnimation
    Width="20"
    Height="20"
    Asset="Fire"
    IsActive="{x:Bind playful:PlayfulMotion.IsStreakAlive(ViewModel.CurrentStreak), Mode=OneWay}"
    Playback="Loop">
    <controls:PlayfulAnimation.Fallback>
        <Path Data="..." Fill="{ThemeResource MarkerBrush}" Stretch="Uniform" />
    </controls:PlayfulAnimation.Fallback>
</controls:PlayfulAnimation>
```

| Property | Default | Meaning |
|---|---|---|
| `Asset` | `Fire` | A `PlayfulAsset` (`ShowUp.Core.Playful`) |
| `Playback` | `Once` | `Once` plays one cycle on load, `Loop` keeps going, `Still` never moves |
| `IsActive` | `true` | `false` rests on the still frame |
| `Fallback` | none | Shown in high contrast and until the animation has loaded |

`Replay()` plays it again, for a host that stays loaded (the cross moment calls it when the caption appears).

What actually shows is decided by `PlayfulMotion.Decide` in Core (tested):

- **High contrast:** the `Fallback` if there is one, otherwise the control collapses. The emoji colours don't follow
  system colours, and decoration is not worth fighting the user's theme.
- **Reduced motion** (`IMotionPreference`, the system "show animations" setting) or `IsActive="False"`: the still
  frame. Noto marks it with a `rest` marker; `PlayfulAssets.RestProgress` holds it, and a test checks it against the
  JSON.
- **Otherwise** as asked. A single play runs from the still frame round to it again, so nothing jumps at the end.

If the animation can't load or play (a missing native library, a renderer error), the player's `FallbackContent`
shows the static Noto emoji instead (`PlayfulAssets.StillUri`, from `Assets/Animations/stills/*.svg`, which Uno's
resizetizer ships as scaled PNGs), and a warning is logged. So a broken animation is a still emoji, never an empty box.

The control is never hit-tested and is out of the automation tree (`AccessibilityView="Raw"`, fallback included):
the text next to it already says what matters.

## Playback per head

- **Uno heads** (Desktop, WebAssembly, Android, iOS): `AnimatedVisualPlayer` and `LottieVisualSource` are built into
  Uno.WinUI and render with Skottie. There is no `Lottie` UnoFeature any more. iOS registers the Skottie renderer
  explicitly in `Main.iOS.cs`, because AOT can't find it by reflection.
- **WinUI:** the same types come from the `CommunityToolkit.WinUI.Lottie` package (Lottie-Windows, MIT), referenced
  for the Windows target only. It needs Win2D (MIT), about 1.7 MB of native code per architecture.
  **Win2D is referenced explicitly at 1.4.0.** Lottie-Windows asks for 1.0.5.1, which keeps its native
  `Microsoft.Graphics.Canvas.dll` under `runtimes/win10-x64/`; the portable RID graph doesn't map `win-x64` to that,
  so a `-r win-x64` build or the Store publish shipped no native DLL and every animation drew nothing.
  `Win2DPackageTests` keeps the pin at 1.3.1 or later (the first version with `win-*` folders). After touching either
  package, check that the publish folder still contains `Microsoft.Graphics.Canvas.dll`.

## Adding an animation

1. **Check the license first** (below). Record the source URL, the author and the license link.
2. Download only from the owner: their GitHub repository or release, or their own site or CDN. Put it in a new, empty
   scratch folder and read it before it goes anywhere near the repo: a Lottie file is JSON, so look for embedded images
   (`assets[].p`), URLs and expressions (`"x": "..."`), which Lottie-Windows does not run.
3. Copy it to `src/ShowUp/Assets/Animations/` under a name of lowercase letters, digits and underscores (Android
   rewrites anything else).
4. Add it to `PlayfulAsset` and `PlayfulAssets` with its `rest` marker frame and frame count (`op - ip`).
5. Add its static SVG from https://github.com/googlefonts/noto-emoji (`2D/svg/emoji_u<codepoint>.svg`, Apache 2.0)
   to `stills/` under the same name.
6. Add rows to [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md) for both files: path, original URL and SHA-256. A
   new source also gets its own section there and an entry in `Credits.All` (Settings → About → Credits) with en and
   cs usage strings.
7. Keep it small. The five animations are 264 KB together, the stills 24 KB.

`ThirdPartyNoticesTests` and `PlayfulAssetsTests` fail if a file in the folder is not in the notices, not in the enum,
has no still image, or its still frame is wrong.

## Which licenses are allowed

The repository is MIT and ships in app stores, so an asset needs a license that allows redistribution, inside a
public repository, without a per-user or paid plan.

| Allowed | Notes |
|---|---|
| CC0, public domain | No attribution needed; credit anyway |
| CC BY 4.0 | Credit the author, link the license, say if you changed it (notices + Credits do this) |
| Apache 2.0 | Ship the license text and the upstream notice (`stills/LICENSE*`), state changes |
| MIT, BSD | Keep the copyright notice and license text |
| SIL OFL 1.1 | Fonts; keep `OFL.txt` with the font |

Not allowed: anything non-commercial (CC BY-NC), no-derivatives terms that block a needed edit, share-alike terms on
code, and store licenses that forbid redistribution or need a plan. Checked and rejected, 2026-12-12:

- **LottieFiles "Lottie Simple License"** (most free animations on lottiefiles.com): a custom license that excludes
  the right to "collect or compile Files from LottieFiles", says nothing about open-source repositories, and puts each
  uploader's word in place of a verifiable author. Not worth the ambiguity.
- **Icons8** (icons, illustrations and their Lottie files): the free tier needs a visible link where the art is used,
  and Icons8 forbids redistributing the files and asks that the originals are not downloadable, which a public
  repository can't honour. Paid plans don't change the redistribution rule.

Approved but not used yet: **Microsoft Fluent Emoji** (https://github.com/microsoft/fluentui-emoji, MIT, © Microsoft
Corporation). Static only (3D PNG, Color, Flat and High Contrast SVG), so it suits illustrated icons. Using its SVGs
would need the `Svg` UnoFeature.
