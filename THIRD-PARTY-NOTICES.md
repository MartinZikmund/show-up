# Third-party notices

Show Up is MIT-licensed (see [`LICENSE`](LICENSE)). It bundles the third-party works below, each under its own
license. Everything listed here is also credited in the app, under Settings → About → Credits.

How to add an asset, and which licenses are allowed: [`docs/playful-assets.md`](docs/playful-assets.md).

## Animated Noto Emoji

- **Source:** https://googlefonts.github.io/noto-emoji-animation/ (files from Google's own CDN,
  `https://fonts.gstatic.com/s/e/notoemoji/latest/<codepoint>/lottie.json`)
- **Author:** Google
- **Copyright:** © Google LLC
- **License:** [Creative Commons Attribution 4.0 International (CC BY 4.0)](https://creativecommons.org/licenses/by/4.0/)
  ([legal code](https://creativecommons.org/licenses/by/4.0/legalcode)), as stated on the source page: "Animated Noto
  Emoji is licensed under CC BY 4.0."
- **Disclaimer:** offered as-is, without warranties, as set out in section 5 of the license.
- **Modifications:** none. The Lottie JSON is byte-for-byte what the CDN served on 2026-12-12; only the file names
  changed.

| File | Emoji | Codepoint | Original URL | SHA-256 |
|---|---|---|---|---|
| `src/ShowUp/Assets/Animations/fire.json` | Fire | U+1F525 | https://fonts.gstatic.com/s/e/notoemoji/latest/1f525/lottie.json | `96199d8e8fea7d90196b95b9a9e56b13af43e3817efe037bd9aa1e5215579838` |
| `src/ShowUp/Assets/Animations/party_popper.json` | Party popper | U+1F389 | https://fonts.gstatic.com/s/e/notoemoji/latest/1f389/lottie.json | `eab1fd7070bffd2965c12a80d2d91cff76683af65019f142acf9a553ee877b5c` |
| `src/ShowUp/Assets/Animations/seedling.json` | Seedling | U+1F331 | https://fonts.gstatic.com/s/e/notoemoji/latest/1f331/lottie.json | `7d5c259025d4e80f24ac8f529b6107f02e2faa6da578729c721b9e73c7f456ce` |
| `src/ShowUp/Assets/Animations/sunrise.json` | Sunrise | U+1F305 | https://fonts.gstatic.com/s/e/notoemoji/latest/1f305/lottie.json | `b2d69742afcca8f1c0828ca63103f7eb98dbc863609699a0ecf30359b6a9434a` |
| `src/ShowUp/Assets/Animations/gem_stone.json` | Gem stone | U+1F48E | https://fonts.gstatic.com/s/e/notoemoji/latest/1f48e/lottie.json | `7d72e50d378fc4c57e8703223ea134500874e4d08456bcf320728dc03d78b602` |

## Noto Emoji (still images)

Shown in place of an animation that can't play (for example when the Lottie player fails to load).

- **Source:** https://github.com/googlefonts/noto-emoji, folder `2D/svg` (raw files from
  `https://raw.githubusercontent.com/googlefonts/noto-emoji/main/2D/svg/<file>`, commit `99701e07d3d1fe1bdbcdb14964547f0fd592966f`)
- **Author:** Google
- **Copyright:** Copyright 2013 Google, Inc. All Rights Reserved.
- **License:** [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0), as stated by that folder's own
  `LICENSE`. Both ship next to the images: `src/ShowUp/Assets/Animations/stills/LICENSE` (upstream, unchanged) and
  `src/ShowUp/Assets/Animations/stills/LICENSE-2.0.txt` (the full license text from apache.org).
- **Modifications:** none in the repository; only the file names changed. At build time Uno's resizetizer
  renders each SVG to PNGs at several scales, and the app ships those.

| File | Original file | SHA-256 |
|---|---|---|
| `src/ShowUp/Assets/Animations/stills/fire.svg` | `2D/svg/emoji_u1f525.svg` | `dbea451b6cba787df0bb9bc84ceec1bed96e499e8b876b80682ce323f83b1a1b` |
| `src/ShowUp/Assets/Animations/stills/party_popper.svg` | `2D/svg/emoji_u1f389.svg` | `4ab7ad6e03994f59b270eca28efc08e408d74a868aa025bb4d4576c195d1e522` |
| `src/ShowUp/Assets/Animations/stills/seedling.svg` | `2D/svg/emoji_u1f331.svg` | `cd0992fa3de629e3887cdf003f879875a9dfa6041a81072055fd0e92a6b5eca7` |
| `src/ShowUp/Assets/Animations/stills/sunrise.svg` | `2D/svg/emoji_u1f305.svg` | `1cd75cf3406a4f226c4abb5bfbe2daad44db287b6e0b8f8a4240359477b36c0e` |
| `src/ShowUp/Assets/Animations/stills/gem_stone.svg` | `2D/svg/emoji_u1f48e.svg` | `ba6ab8c4d6b046e24e3a898f0372d4e69225f60cf25e818e60b8efb653f2b57c` |

The repository's root `LICENSE` is the SIL OFL (it covers the fonts). The PNG folder carries no license of its own,
so only the SVGs, whose folder states Apache 2.0, are used.

## Barlow (font)

- **File:** `src/ShowUp/Assets/Fonts/BarlowCondensed-SemiBold.ttf`
- **Source:** https://github.com/jpt/barlow
- **Copyright:** Copyright 2017 The Barlow Project Authors
- **License:** [SIL Open Font License 1.1](https://openfontlicense.org/open-font-license-official-text/), full text
  in `src/ShowUp/Assets/Fonts/OFL.txt`
- **Modifications:** none

## Windows Community Toolkit (source copy)

- **Files:** `src/ShowUp/ThirdParty/CommunityToolkit/` (what was copied and changed: that folder's `README.md`)
- **Source:** https://github.com/CommunityToolkit/Windows, tag `v8.2.251219`
- **Copyright:** © .NET Foundation and Contributors
- **License:** MIT, full text in `src/ShowUp/ThirdParty/CommunityToolkit/LICENSE.md`

## Lottie-Windows (Windows only, NuGet `CommunityToolkit.WinUI.Lottie`)

Plays the animations on the WinUI head. The other heads use the Lottie player built into Uno Platform.

- **Source:** https://github.com/CommunityToolkit/Lottie-Windows
- **Copyright:** © .NET Foundation and Contributors
- **License:** MIT ([LICENSE.md](https://github.com/CommunityToolkit/Lottie-Windows/blob/main/LICENSE.md))

## Win2D (Windows only, NuGet `Microsoft.Graphics.Win2D`, needed by Lottie-Windows)

- **Source:** https://github.com/microsoft/Win2D
- **Copyright:** © Microsoft Corporation
- **License:** MIT ([LICENSE.txt](https://github.com/microsoft/Win2D/blob/winappsdk/main/LICENSE.txt))

## Not third-party

- `src/ShowUp/Assets/Sounds/*.wav`: synthesized by `tools/generate-marker-sounds.py`, CC0 (see that folder's
  `LICENSE.md`).
- `catalog/heroes/*.jpg`: original abstract art from `tools/hero-art`.
- `src/ShowUp/Assets/Paper/*.png`: generated by `tools/generate-paper-grain.py`.
