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

## Program photos

- **Source:** https://stocksnap.io, one page per photo (below)
- **Authors:** the photographers named below, as credited by StockSnap
- **License:** [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/), as stated on each photo's own page and
  on https://stocksnap.io/license (checked on 2026-12-30). CC0 asks for no credit; we give it gladly.
- **Modifications:** cropped, some mirrored or softened, resized to 1400x788, turned black and white, darkened and
  recompressed by `tools/prepare-photos.py`, which holds the exact values. The app lays the program's color and a shade
  over them.
- The people in the photos don't endorse Show Up or any program in it.

| File | Photographer | Original | SHA-256 |
|---|---|---|---|
| `src/ShowUp/Assets/Photos/ropes.jpg` | [Scott Webb](https://stocksnap.io/author/5007) | https://stocksnap.io/photo/girl-woman-MRTPJW5I7U | `8c9807aa505e09c5d95c2700b49f512a42ec24beacd142fb5dee8ccec75e75aa` |
| `src/ShowUp/Assets/Photos/headphones.jpg` | [Leeroy](https://stocksnap.io/author/374) | https://stocksnap.io/photo/bodybuilder-muscles-O8HQW8Q465 | `3f120ab8ed08054dc9944327599841f6cfbdefaf4f8ab27420b14a6061a6845f` |
| `src/ShowUp/Assets/Photos/kick.jpg` | [Khusen Rustamov](https://stocksnap.io/author/34661) | https://stocksnap.io/photo/girl-kickboxing-CBZ63WHPRO | `6d1cc9dc4c548ec2f004a5f21ac07d11bb4618dc0eba2cd69411ac1672d4cd62` |
| `src/ShowUp/Assets/Photos/yoga.jpg` | [Matt Moloney](https://stocksnap.io/author/mattmoloney) | https://stocksnap.io/photo/yoga-woman-F1W6UYF8HR | `fbabd452e6a290cd6d3cf8b0101e22d81884ee9febb89218c74d45db9e39cd5a` |
| `src/ShowUp/Assets/Photos/run.jpg` | [Wyncliffe](https://stocksnap.io/author/wyncliffe) | https://stocksnap.io/photo/jogging-person-MOCYVPKFSG | `768f43188fad51d93c88ea8b5626a38faba44f23639f3d5de8ca68f2ed55b983` |
| `src/ShowUp/Assets/Photos/back.jpg` | [Scott Webb](https://stocksnap.io/author/5007) | https://stocksnap.io/photo/girl-woman-ZFIQC5CZRP | `c1efd7bc606d5957f7bd3f8ff4e9766363332087b901f2883c9c3738847756a5` |
| `src/ShowUp/Assets/Photos/barbell.jpg` | [Łukasz Popardowski](https://stocksnap.io/author/22031) | https://stocksnap.io/photo/weights-fitness-3H89EH3WIJ | `3da0d52b69c43e74597d7b65bbf80e7410163274284ac23c69399efea72a5640` |
| `src/ShowUp/Assets/Photos/steps.jpg` | [Direct Media](https://stocksnap.io/author/directmedia) | https://stocksnap.io/photo/fitness-runner-OJRAM6WIRV | `48f52bdff7e5263bc48071c6fe56a17e372eae6fe003b8e5e0591c6f0b925bf2` |
| `src/ShowUp/Assets/Photos/pushup.jpg` | [Direct Media](https://stocksnap.io/author/directmedia) | https://stocksnap.io/photo/push-ups-JULNNLCZ8X | `b0a6c7496ab767fc4dd9e99cd0a0422fb353745938c458cd944187e6876d4ea9` |
| `src/ShowUp/Assets/Photos/jump.jpg` | [Joshua Earle](https://stocksnap.io/author/306) | https://stocksnap.io/photo/valley-cliff-Q0RDNV0WUK | `732bd9734f584778fe2a99306b9e0c51e21d0933780d0f5c47a01bf8cd1290b0` |
| `src/ShowUp/Assets/Photos/ring.jpg` | [Skitter Photo](https://stocksnap.io/author/402) | https://stocksnap.io/photo/kickboxing-fighting-7683881689 | `5c9a3ca4aebe4a6b4c2fa9e5a1494e6499011f79efb9440b17138d598a03e87f` |
| `src/ShowUp/Assets/Photos/handstand.jpg` | [Spencer Selover](https://stocksnap.io/author/spencerselover) | https://stocksnap.io/photo/man-handstand-93SV2CNFGG | `730d3c18dc0f779b0680a83b81013d8f843061a5d018b27c4e523898f8e75c08` |

## Sofia Sans (font)

- **File:** `src/ShowUp/Assets/Fonts/SofiaSansExtraCondensed-ExtraBold.ttf`
- **Source:** https://github.com/lettersoup/Sofia-Sans
- **Copyright:** Copyright 2019 The Sofia Sans Project Authors
- **License:** [SIL Open Font License 1.1](https://openfontlicense.org/open-font-license-official-text/), full text
  in `src/ShowUp/Assets/Fonts/OFL.txt`
- **Modifications:** the static weight 800 cut from the variable Sofia Sans Extra Condensed (fontTools instancer)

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
